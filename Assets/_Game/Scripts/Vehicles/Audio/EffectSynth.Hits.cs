using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Sounds that play once: crashes, glass, parts on the road, doors, the handbrake, buttons and ticks.</summary>
    public static partial class EffectSynth
    {
        /// <summary>Metal that folds: a blow, sheet metal that rings out of tune and a rustle of small bits.</summary>
        public static float[] Crash(bool heavy, int seed)
        {
            int count = (int)((heavy ? 1.3f : 0.6f) * Rate);
            float[] noise = SoundMath.Noise(count, seed);
            System.Random random = new System.Random(seed + 1);
            float[] hits = new float[count];
            int crunches = heavy ? 11 : 3;
            for (int k = 0; k < crunches; k++)
            {
                int start = k == 0 ? 0 : (int)(random.NextDouble() * count * 0.4d);
                float strong = k == 0 ? 1f : 0.2f + 0.5f * (float)random.NextDouble();
                for (int i = 0; i < 2600 && start + i < count; i++)
                {
                    hits[start + i] += strong * noise[start + i] * Mathf.Exp(-i * 0.0028f);
                }
            }
            float[] sound = new float[count];
            for (int i = 0; i < count; i++)
            {
                sound[i] = hits[i] * 0.5f;
            }
            float[] metal = { 187f, 313f, 466f, 731f, 1163f, 1890f };
            for (int i = 0; i < metal.Length; i++)
            {
                SoundMath.AddRing(hits, sound, metal[i] * (heavy ? 0.82f : 1.12f), heavy ? 16f : 9f, 16f / (1f + i * 0.2f), false);
            }
            Add(sound, Thud(0.5f, heavy ? 44f : 62f, heavy ? 8f : 13f, seed + 2), 0f, heavy ? 1.6f : 0.8f);
            SoundMath.LowPass(sound, 5200f, false);
            SoundMath.Level(sound, 0.4f, 4f);
            SoundMath.Drive(sound, heavy ? 1.8f : 1.2f);
            return SoundMath.Edges(SoundMath.Level(sound, heavy ? 0.26f : 0.2f), 0.001f, 0.2f);
        }

        public static float[] Glass()
        {
            System.Random random = new System.Random(51);
            float[] sound = SoundMath.Noise((int)(0.9f * Rate), 52);
            for (int i = 0; i < sound.Length; i++)
            {
                sound[i] *= 0.7f * Mathf.Exp(-i / (float)Rate * 26f);
            }
            SoundMath.HighPass(sound, 1800f, false);
            for (int k = 0; k < 34; k++)
            {
                // Every splinter has its own tone.
                int start = (int)(Math.Pow(random.NextDouble(), 1.7d) * 0.6d * Rate);
                float hz = 2300f + 5200f * (float)random.NextDouble();
                float strong = 0.05f + 0.16f * (float)random.NextDouble();
                for (int i = 0; i < 2200 && start + i < sound.Length; i++)
                {
                    float t = i / (float)Rate;
                    sound[start + i] += strong * Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-t * 55f);
                }
            }
            return SoundMath.Edges(SoundMath.Level(sound, 0.16f), 0.001f, 0.1f);
        }

        /// <summary>A bumper or door that falls on the road and bounces.</summary>
        public static float[] PartOff()
        {
            float[] sound = new float[(int)(1.1f * Rate)];
            float at = 0f;
            float strong = 1f;
            float pause = 0.26f;
            for (int k = 0; k < 6; k++)
            {
                Add(sound, Clank(0.35f, k % 2 == 0 ? 1f : 1.17f, 60 + k), at, strong);
                at += pause;
                pause *= 0.68f;
                strong *= 0.66f;
            }
            return SoundMath.Edges(SoundMath.Level(sound, 0.18f), 0.001f, 0.15f);
        }

        /// <summary>The roof or the side on the road.</summary>
        public static float[] RollThump()
        {
            float[] sound = Thud(0.7f, 41f, 7f, 81);
            Add(sound, Crash(false, 82), 0.02f, 0.5f);
            return SoundMath.Edges(SoundMath.Level(sound, 0.28f), 0.002f, 0.2f);
        }

        // ---------------------------------------------------------------- inside and doors

        /// <summary>The ratchet going up, or the single click of letting go.</summary>
        public static float[] Handbrake(bool on)
        {
            float[] sound = new float[(int)(0.34f * Rate)];
            int clicks = on ? 5 : 1;
            for (int k = 0; k < clicks; k++)
            {
                Add(sound, Tap(on ? 1500f + 90f * k : 900f, 90 + k), 0.045f * k, 0.8f);
            }
            if (!on)
            {
                Add(sound, Thud(0.16f, 130f, 30f, 96), 0.05f, 0.7f);
            }
            return SoundMath.Edges(SoundMath.Level(sound, 0.12f), 0.001f, 0.05f);
        }

        public static float[] Click()
        {
            float[] sound = new float[(int)(0.09f * Rate)];
            Add(sound, Tap(1900f, 97), 0f, 1f);
            Add(sound, Tap(1300f, 98), 0.035f, 0.5f);
            return SoundMath.Edges(SoundMath.Level(sound, 0.09f), 0.001f, 0.02f);
        }

        public static float[] Tick(bool on)
        {
            return SoundMath.Edges(SoundMath.Level(Tap(on ? 2350f : 1750f, 99), 0.11f), 0.0005f, 0.01f);
        }

        public static float[] DoorOpen()
        {
            float[] sound = new float[(int)(0.3f * Rate)];
            Add(sound, Tap(700f, 101), 0f, 1f);
            Add(sound, Tap(480f, 102), 0.05f, 1f);
            Add(sound, Thud(0.2f, 120f, 26f, 103), 0.05f, 0.6f);
            return SoundMath.Edges(SoundMath.Level(sound, 0.13f), 0.001f, 0.06f);
        }

        /// <summary>A cheap door is thin and tinny, a good one falls shut with one full thud.</summary>
        public static float[] DoorShut(bool solid)
        {
            float[] sound = Thud(0.4f, solid ? 68f : 105f, solid ? 13f : 18f, 104);
            Add(sound, Tap(solid ? 420f : 860f, 105), 0.004f, solid ? 0.3f : 0.9f);
            if (!solid)
            {
                Add(sound, Clank(0.2f, 0.8f, 106), 0.006f, 0.3f);
            }
            return SoundMath.Edges(SoundMath.Level(sound, 0.2f), 0.001f, 0.1f);
        }

        /// <summary>Locked or unlocked.</summary>
        public static float[] Chirp()
        {
            return Make(0.16f, t => t > 0.07f && t < 0.09f ? 0f : Mathf.Sin(2f * Mathf.PI * (t < 0.08f ? 1900f : 2300f) * t), 0.22f, 0.002f, 0.02f);
        }

        // ---------------------------------------------------------------- pieces

        private static float[] Clank(float seconds, float pitch, int seed)
        {
            float[] noise = SoundMath.Noise((int)(seconds * Rate), seed);
            for (int i = 0; i < noise.Length; i++)
            {
                noise[i] *= Mathf.Exp(-i * 0.012f);
            }
            float[] sound = new float[noise.Length];
            float[] tones = { 412f, 697f, 1130f, 1745f };
            for (int i = 0; i < tones.Length; i++)
            {
                SoundMath.AddRing(noise, sound, tones[i] * pitch, 14f, 16f / (1f + i * 0.2f), false);
            }
            return sound;
        }

        private static float[] Thud(float seconds, float hz, float fade, int seed)
        {
            float[] noise = SoundMath.Noise((int)(seconds * Rate), seed);
            SoundMath.LowPass(noise, hz * 5f, false);
            for (int i = 0; i < noise.Length; i++)
            {
                float t = i / (float)Rate;
                // The tone sinks a little, like a drum.
                float turns = hz * t + hz * 0.6f * (1f - Mathf.Exp(-t * 40f)) / 40f;
                noise[i] = (Mathf.Sin(2f * Mathf.PI * turns) + noise[i] * 1.6f * Mathf.Exp(-t * 20f)) * Mathf.Exp(-t * fade);
            }
            return noise;
        }

        private static float[] Tap(float hz, int seed)
        {
            float[] noise = SoundMath.Noise((int)(0.05f * Rate), seed);
            for (int i = 0; i < noise.Length; i++)
            {
                float t = i / (float)Rate;
                noise[i] = (noise[i] * 0.5f + Mathf.Sin(2f * Mathf.PI * hz * t)) * Mathf.Exp(-t * 170f);
            }
            return noise;
        }

        private static void Add(float[] into, float[] what, float at, float gain)
        {
            int start = (int)(at * Rate);
            for (int i = 0; i < what.Length && start + i < into.Length; i++)
            {
                into[start + i] += what[i] * gain;
            }
        }

        private static float[] Make(float seconds, Func<float, float> sample, float loudness, float fadeIn, float fadeOut)
        {
            float[] data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = sample(i / (float)Rate);
            }
            return SoundMath.Edges(SoundMath.Level(data, loudness), fadeIn, fadeOut);
        }
    }
}
