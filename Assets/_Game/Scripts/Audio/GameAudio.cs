using System;
using CityGame.Core;
using UnityEngine;

namespace CityGame.Audio
{
    /// <summary>The sliders of the Sound tab. The order is the order on the page; the names of the saved settings do not depend on it.</summary>
    public enum SoundGroup
    {
        Master,
        Voice,
        OwnEngine,
        OtherEngines,
        CarMusic,
        Ambience,
        ShopMusic,
        Effects,
        Phone
    }

    /// <summary>
    /// How loud each kind of sound is, kept on this computer (PlayerPrefs) and used at once. Every sound source in the game asks
    /// <see cref="Gain"/> of its group. The slider is a loudness (0..1), the gain is its square, so the lower half of a slider is really
    /// quiet: an engine at 20 % is 28 dB down. Voices are the exception: their slider goes to 400 % and is a plain multiplication, with a
    /// limiter behind it (<see cref="Voice.VoiceLimiter"/>).
    /// </summary>
    public static class GameAudio
    {
        public const int Count = 9;
        public const float MaxVoice = 4f;
        private const string KeyDuck = "sound.duck";
        /// <summary>Before there were two engine sliders this was the one for all cars.</summary>
        private const string KeyOldEngines = "vehicles.sound.engine";

        public static readonly string[] Names =
        {
            "Master", "Voice chat", "Own engine", "Other cars' engines", "Car music and radio", "Ambience", "Shop and cafe music", "Effects", "Phone"
        };

        private static readonly string[] Keys =
        {
            "sound.master", "voice.output", "sound.engine.own", "sound.engine.other", "sound.carmusic", "sound.ambience", "sound.shopmusic", "sound.effects", "sound.phone"
        };

        private static readonly float[] Values = new float[Count];
        private static readonly float[] Gains = new float[Count];
        private static bool loaded;
        private static bool duck;

        /// <summary>A slider moved: sounds that are playing already look again.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear()
        {
            loaded = false;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyMaster()
        {
            if (!HeadlessMode.Active)
            {
                AudioListener.volume = Gain(SoundGroup.Master);
            }
        }

        /// <summary>The highest place of a slider: 1, and 4 (400 %) for voices.</summary>
        public static float Most(SoundGroup group)
        {
            return group == SoundGroup.Voice ? MaxVoice : 1f;
        }

        /// <summary>What a slider place does to the sound.</summary>
        public static float GainOf(SoundGroup group, float place)
        {
            place = Mathf.Clamp(float.IsNaN(place) ? 0f : place, 0f, Most(group));
            return group == SoundGroup.Voice ? place : place * place;
        }

        /// <summary>The place of the slider.</summary>
        public static float Get(SoundGroup group)
        {
            Load();
            return Values[(int)group];
        }

        public static void Set(SoundGroup group, float place)
        {
            Load();
            place = Mathf.Clamp(float.IsNaN(place) ? 0f : place, 0f, Most(group));
            int i = (int)group;
            if (place == Values[i])
            {
                return;
            }
            Values[i] = place;
            Gains[i] = GainOf(group, place);
            PlayerPrefs.SetFloat(Keys[i], place);
            if (group == SoundGroup.Master)
            {
                ApplyMaster();
            }
            Changed?.Invoke();
        }

        /// <summary>What a sound of this group has to multiply its own loudness with. Asked every frame, so it is only a lookup.</summary>
        public static float Gain(SoundGroup group)
        {
            Load();
            return Gains[(int)group];
        }

        /// <summary>Lower engine sounds while someone is talking (off unless the player wants it).</summary>
        public static bool DuckEngines
        {
            get
            {
                Load();
                return duck;
            }
            set
            {
                Load();
                duck = value;
                PlayerPrefs.SetInt(KeyDuck, value ? 1 : 0);
            }
        }

        /// <summary>Forgets the cached values (tests change PlayerPrefs underneath).</summary>
        public static void Reload()
        {
            loaded = false;
            ApplyMaster();
        }

        private static void Load()
        {
            if (loaded)
            {
                return;
            }
            loaded = true;
            float engines = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyOldEngines, 1f));
            for (int i = 0; i < Count; i++)
            {
                SoundGroup group = (SoundGroup)i;
                float standard = group == SoundGroup.OwnEngine || group == SoundGroup.OtherEngines ? engines : 1f;
                Values[i] = Mathf.Clamp(PlayerPrefs.GetFloat(Keys[i], standard), 0f, Most(group));
                Gains[i] = GainOf(group, Values[i]);
            }
            duck = PlayerPrefs.GetInt(KeyDuck, 0) != 0;
        }
    }
}
