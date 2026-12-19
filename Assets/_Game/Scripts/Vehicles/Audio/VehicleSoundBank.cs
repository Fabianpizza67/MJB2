using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The seatbelt chime and the tune of a radio in somebody else's car, made in code when first needed. All other car sounds: <see cref="CarSoundBank"/>.</summary>
    public static class VehicleSoundBank
    {
        public const int Rate = 22050;

        private static AudioClip chime;
        private static AudioClip music;

        /// <summary>The soft two-tone seatbelt reminder.</summary>
        public static AudioClip Chime
        {
            get
            {
                if (chime == null)
                {
                    chime = Shot("CarChime", 0.9f, (t, i) => Bell(t, 880f) + (t > 0.28f ? Bell(t - 0.28f, 698f) : 0f));
                }
                return chime;
            }
        }

        /// <summary>What others hear of a radio: the same simple made-up tune for every car (what somebody really listens to stays private).</summary>
        public static AudioClip Music
        {
            get
            {
                if (music == null)
                {
                    music = Loop("CarMusic", 8f, MusicSample);
                }
                return music;
            }
        }

        private static float Bell(float t, float hz)
        {
            return Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-t * 5f) * Mathf.Clamp01(t * 200f);
        }

        private static readonly float[] Bass = { 55f, 55f, 65.41f, 73.42f, 55f, 55f, 82.41f, 73.42f };
        private static readonly float[] Tune = { 220f, 261.6f, 329.6f, 293.7f, 220f, 329.6f, 392f, 293.7f, 261.6f, 220f, 246.9f, 293.7f, 329.6f, 293.7f, 261.6f, 246.9f };

        private static float MusicSample(float t, int i)
        {
            float beat = t * 2f;
            float inBeat = beat - Mathf.Floor(beat);
            float kick = Mathf.Sin(2f * Mathf.PI * (48f + 60f * Mathf.Exp(-inBeat * 20f)) * inBeat * 0.5f) * Mathf.Exp(-inBeat * 6f);
            float half = beat * 2f;
            float inHalf = half - Mathf.Floor(half);
            float bass = Mathf.Sin(2f * Mathf.PI * Bass[(int)(beat / 2f) % Bass.Length] * t);
            float tune = Mathf.Sin(2f * Mathf.PI * Tune[(int)half % Tune.Length] * t) * Mathf.Exp(-inHalf * 3f);
            return 0.8f * kick + 0.5f * bass + 0.3f * tune;
        }

        private static AudioClip Loop(string name, float seconds, System.Func<float, int, float> sample)
        {
            return Build(name, seconds, sample, true);
        }

        private static AudioClip Shot(string name, float seconds, System.Func<float, int, float> sample)
        {
            return Build(name, seconds, sample, false);
        }

        private static AudioClip Build(string name, float seconds, System.Func<float, int, float> sample, bool loop)
        {
            int count = Mathf.RoundToInt(seconds * Rate);
            float[] data = new float[count];
            float peak = 0.0001f;
            for (int i = 0; i < count; i++)
            {
                data[i] = sample(i / (float)Rate, i);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float gain = 0.9f / peak;
            int fade = loop ? 0 : Mathf.Min(64, count / 4);
            for (int i = 0; i < count; i++)
            {
                float edge = fade > 0 && i >= count - fade ? (count - i) / (float)fade : 1f;
                data[i] *= gain * edge;
            }
            if (loop)
            {
                // Blend the last few milliseconds into the start so noise-based loops do not click.
                int blend = Mathf.Min(220, count / 8);
                for (int i = 0; i < blend; i++)
                {
                    float w = i / (float)blend;
                    data[count - blend + i] = data[count - blend + i] * (1f - w) + data[i] * w;
                }
            }
            AudioClip clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
