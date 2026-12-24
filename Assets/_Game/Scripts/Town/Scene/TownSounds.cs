using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>The soft murmur of people who talk: no words, only the melody of a voice, made from numbers.</summary>
    public static class TownSounds
    {
        public const float MurmurMetres = 13f;
        private const int Kinds = 3;
        private const float Seconds = 6f;
        private static readonly AudioClip[] Clips = new AudioClip[Kinds];

        public static AudioClip Murmur(int who)
        {
            int kind = who % Kinds;
            if (Clips[kind] == null)
            {
                float[] data = MurmurSamples(kind);
                Clips[kind] = AudioClip.Create("Murmur" + kind, data.Length, 1, SoundMath.Rate, false);
                Clips[kind].SetData(data, 0);
            }
            return Clips[kind];
        }

        /// <summary>Syllables of different length and height, through two moving mouth tones, with breaths between the sentences.</summary>
        public static float[] MurmurSamples(int kind)
        {
            int n = (int)(SoundMath.Rate * Seconds);
            float[] data = new float[n];
            System.Random random = new System.Random(900 + kind);
            float basis = kind == 0 ? 112f : kind == 1 ? 196f : 150f;
            float phase = 0f;
            int at = (int)(SoundMath.Rate * 0.15f);
            while (at < n - SoundMath.Rate * 0.4f)
            {
                int syllables = random.Next(4, 10);
                for (int s = 0; s < syllables && at < n - SoundMath.Rate * 0.35f; s++)
                {
                    int length = (int)(SoundMath.Rate * (0.09f + 0.13f * (float)random.NextDouble()));
                    float hz = basis * (1.12f - 0.24f * s / syllables + 0.16f * (float)(random.NextDouble() - 0.5d));
                    float open = 380f + 380f * (float)random.NextDouble();
                    float front = 900f + 900f * (float)random.NextDouble();
                    float loud = 0.6f + 0.4f * (float)random.NextDouble();
                    for (int i = 0; i < length; i++)
                    {
                        phase += hz / SoundMath.Rate;
                        phase -= Mathf.Floor(phase);
                        float swell = Mathf.Sin(Mathf.PI * i / length);
                        float sample = 0f;
                        for (int h = 1; h <= 12; h++)
                        {
                            float tone = hz * h;
                            float a = 1f / (1f + Mathf.Pow((tone - open) / 130f, 2f)) + 0.45f / (1f + Mathf.Pow((tone - front) / 170f, 2f)) + 0.12f / h;
                            sample += a * Mathf.Sin(2f * Mathf.PI * phase * h);
                        }
                        data[at + i] += sample * swell * swell * loud;
                    }
                    at += length + (int)(SoundMath.Rate * 0.03f * (float)random.NextDouble());
                }
                at += (int)(SoundMath.Rate * (0.25f + 0.5f * (float)random.NextDouble()));
            }
            // Through a scarf: no sharp edges.
            SoundMath.LowPass(data, 1500f, true);
            return SoundMath.Level(data, 0.14f);
        }
    }
}
