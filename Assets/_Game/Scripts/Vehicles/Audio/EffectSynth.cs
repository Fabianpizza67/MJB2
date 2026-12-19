using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Car sounds that are not engine loops: starting and stopping, tyres, road and wind, horns and sirens. Crashes: EffectSynth.Hits.cs.</summary>
    public static partial class EffectSynth
    {
        private const int Rate = SoundMath.Rate;

        // ---------------------------------------------------------------- starting and stopping

        public static float[] Start(bool big)
        {
            EngineVoice v = EngineVoices.Of(big ? EngineKind.Police : EngineKind.SmallPetrol);
            const float crank = 0.55f;
            float[] sound = EngineSynth.Run(v, 1.35f, 21, t => t < crank ? 230f + 40f * Mathf.Sin(t * 70f) : Mathf.Lerp(1900f, 850f, Mathf.Clamp01((t - crank) / 0.7f)),
                t => t < crank ? 0.35f : 1f);
            for (int i = 0; i < (int)(crank * Rate); i++)
            {
                // The starter motor itself.
                float t = i / (float)Rate;
                sound[i] += 0.16f * Mathf.Sin(2f * Mathf.PI * (big ? 280f : 350f) * t) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 11f * t)) * Mathf.Clamp01(t * 30f);
            }
            return SoundMath.Edges(SoundMath.Level(sound, 0.17f), 0.01f, 0.45f);
        }

        public static float[] Stop(bool big)
        {
            EngineVoice v = EngineVoices.Of(big ? EngineKind.Police : EngineKind.SmallPetrol);
            float[] sound = EngineSynth.Run(v, 0.8f, 22, t => 800f * Mathf.Clamp01(1f - t / 0.75f) + 60f, t => Mathf.Clamp01(1.1f - t * 1.35f));
            return SoundMath.Edges(SoundMath.Level(sound, 0.14f), 0.005f, 0.2f);
        }

        /// <summary>The engine dies in gear: a few hard knocks and a last thud.</summary>
        public static float[] Stall()
        {
            float[] sound = EngineSynth.Run(EngineVoices.Of(EngineKind.SmoothPetrol), 0.95f, 23, t => Mathf.Lerp(620f, 140f, Mathf.Clamp01(t / 0.6f)),
                t => t < 0.65f ? 0.6f + 1.4f * Mathf.Abs(Mathf.Sin(t * 21f)) : 0.1f);
            Add(sound, Thud(0.3f, 58f, 9f, 24), 0.55f, 0.6f);
            return SoundMath.Edges(SoundMath.Level(sound, 0.2f), 0.005f, 0.2f);
        }

        /// <summary>An electric car says with two soft tones that it is on or off.</summary>
        public static float[] Electric(bool on)
        {
            return Make(0.75f, t =>
            {
                float later = t - 0.16f;
                return Mathf.Sin(2f * Mathf.PI * (on ? 392f : 523f) * t) * Mathf.Exp(-t * 5f)
                    + (later > 0f ? Mathf.Sin(2f * Mathf.PI * (on ? 587f : 349f) * later) * Mathf.Exp(-later * 5f) : 0f);
            }, 0.1f, 0.01f, 0.1f);
        }

        /// <summary>Unburnt fuel in a hot exhaust.</summary>
        public static float[] Crackle(int seed)
        {
            System.Random random = new System.Random(seed);
            float[] noise = SoundMath.Noise((int)(0.5f * Rate), seed + 1);
            float[] pops = new float[noise.Length];
            for (float at = 0f; at < 0.34f; at += 0.03f + 0.1f * (float)random.NextDouble())
            {
                int start = (int)(at * Rate);
                float strong = 0.4f + 0.6f * (float)random.NextDouble();
                for (int i = 0; i < 1400 && start + i < pops.Length; i++)
                {
                    pops[start + i] += strong * noise[start + i] * Mathf.Exp(-i * 0.0055f);
                }
            }
            float[] sound = (float[])pops.Clone();
            SoundMath.AddRing(pops, sound, 145f, 4f, 3f, false);
            SoundMath.LowPass(sound, 2600f, false);
            return SoundMath.Edges(SoundMath.Level(sound, 0.2f), 0.001f, 0.08f);
        }

        public static float[] Turbo()
        {
            float[] sound = SoundMath.Noise(Rate / 2, 31);
            SoundMath.HighPass(sound, 2600f, true);
            SoundMath.LowPass(sound, 5200f, true);
            SoundMath.AddTone(sound, 3150f, 0.5f);
            SoundMath.AddTone(sound, 3172f, 0.3f, 0.4f);
            return SoundMath.Level(sound, 0.12f);
        }

        /// <summary>The turbo lets its air go when the throttle closes.</summary>
        public static float[] BlowOff()
        {
            float[] sound = SoundMath.Noise((int)(0.42f * Rate), 32);
            SoundMath.HighPass(sound, 1400f, false);
            for (int i = 0; i < sound.Length; i++)
            {
                float t = i / (float)Rate;
                sound[i] *= Mathf.Exp(-t * 9f) * (0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 34f * t));
            }
            return SoundMath.Edges(SoundMath.Level(sound, 0.13f), 0.008f, 0.1f);
        }

        // ---------------------------------------------------------------- tyres, road and wind

        public static float[] Squeal()
        {
            float[] noise = SoundMath.Noise(Rate, 41);
            float[] sound = new float[Rate];
            SoundMath.AddRing(noise, sound, 1020f, 22f, 9f, true);
            SoundMath.AddRing(noise, sound, 1330f, 26f, 7f, true);
            SoundMath.AddRing(noise, sound, 2100f, 14f, 2.5f, true);
            return Shake(sound, 9f, 0.25f, 23f, 0.15f, 0.2f);
        }

        public static float[] RoadSmooth()
        {
            return Rumble(1.6f, 42, 70f, 620f, 0f, 0f);
        }

        public static float[] RoadRough()
        {
            return Rumble(1.6f, 43, 50f, 420f, 17f, 0.8f);
        }

        public static float[] RoadGrass()
        {
            return Rumble(1.6f, 44, 160f, 2400f, 7f, 0.35f);
        }

        public static float[] WindShut()
        {
            return Rumble(2.2f, 45, 60f, 300f, 0f, 0f);
        }

        public static float[] WindOpen()
        {
            return Shake(Rumble(2.2f, 46, 110f, 1500f, 0f, 0f), 1.4f, 0.2f, 11f, 0.22f, 0.2f);
        }

        /// <summary>Over a kerb.</summary>
        public static float[] Bump()
        {
            return SoundMath.Edges(SoundMath.Level(Thud(0.28f, 62f, 16f, 47), 0.26f), 0.002f, 0.08f);
        }

        /// <summary>Metal along a wall, as long as it lasts.</summary>
        public static float[] Scrape()
        {
            float[] noise = SoundMath.Noise((int)(1.2f * Rate), 71);
            float[] sound = new float[noise.Length];
            for (int i = 0; i < sound.Length; i++)
            {
                sound[i] = noise[i] * 0.12f;
            }
            SoundMath.AddRing(noise, sound, 640f, 9f, 5f, true);
            SoundMath.AddRing(noise, sound, 1480f, 12f, 6f, true);
            SoundMath.AddRing(noise, sound, 2750f, 14f, 5f, true);
            return Shake(sound, 13f, 0.3f, 31f, 0.25f, 0.18f);
        }

        /// <summary>Wide noise between two tones; the knocks are stones and planks.</summary>
        private static float[] Rumble(float seconds, int seed, float low, float high, float knocks, float knockGain)
        {
            int count = (int)(seconds * Rate);
            float[] sound = SoundMath.Noise(count, seed);
            SoundMath.LowPass(sound, high, true);
            SoundMath.LowPass(sound, high * 2f, true);
            SoundMath.HighPass(sound, low, true);
            SoundMath.Level(sound, 0.2f, 4f);
            System.Random random = new System.Random(seed + 1);
            int inLoop = Mathf.RoundToInt(knocks * seconds);
            for (int k = 0; k < inLoop; k++)
            {
                int start = (int)((k + 0.35d * random.NextDouble()) * count / inLoop);
                float strong = knockGain * (0.6f + 0.4f * (float)random.NextDouble());
                for (int i = 0; i < 1800; i++)
                {
                    float t = i / (float)Rate;
                    sound[(start + i) % count] += strong * Mathf.Sin(2f * Mathf.PI * 105f * t) * Mathf.Exp(-t * 60f);
                }
            }
            return SoundMath.Level(sound, 0.2f);
        }

        /// <summary>Makes a loop swell in two rhythms that both fit into it.</summary>
        private static float[] Shake(float[] sound, float hz, float much, float otherHz, float otherMuch, float loudness)
        {
            float[] swell = new float[sound.Length];
            SoundMath.AddTone(swell, hz, much);
            SoundMath.AddTone(swell, otherHz, otherMuch, 0.3f);
            for (int i = 0; i < sound.Length; i++)
            {
                sound[i] *= 1f + swell[i];
            }
            return SoundMath.Level(sound, loudness);
        }

        // ---------------------------------------------------------------- horns and sirens

        /// <summary>A horn of one or more tones, each with its overtones up to a limit.</summary>
        public static float[] Horn(float[] tones, float bright)
        {
            float[] sound = new float[Rate / 2];
            for (int k = 0; k < tones.Length; k++)
            {
                for (int h = 1; h * tones[k] < bright; h++)
                {
                    SoundMath.AddTone(sound, tones[k] * h, 1f / Mathf.Pow(h, 0.85f), 0.17f * h * (k + 1));
                }
            }
            SoundMath.Level(sound, 0.4f, 4f);
            SoundMath.Drive(sound, 1.3f);
            return SoundMath.Level(sound, 0.24f);
        }

        /// <summary>The Dutch two-tone: high and low in turn, without a slide between them.</summary>
        public static float[] TwoTone()
        {
            return Siren(1.4f, t => t < 0.7f ? 500f : 375f, 0.24f);
        }

        /// <summary>A slow howl up and down, softer than the two-tone.</summary>
        public static float[] Wail()
        {
            return Siren(4f, t => 760f - 330f * Mathf.Cos(2f * Mathf.PI * t / 4f), 0.16f);
        }

        private static float[] Siren(float seconds, Func<float, float> tone, float loudness)
        {
            float[] sound = new float[(int)(seconds * Rate)];
            double turns = 0d;
            for (int i = 0; i < sound.Length; i++)
            {
                turns += tone(i / (float)Rate) / Rate;
            }
            // Stretched by a hair, so the last wave ends where the first begins.
            double fit = Math.Round(turns) / turns;
            double phase = 0d;
            for (int i = 0; i < sound.Length; i++)
            {
                double p = 2d * Math.PI * phase;
                sound[i] = (float)(Math.Sin(p) + 0.45d * Math.Sin(2d * p) + 0.3d * Math.Sin(3d * p) + 0.12d * Math.Sin(5d * p));
                phase += tone(i / (float)Rate) / Rate * fit;
            }
            SoundMath.Drive(sound, 0.9f);
            return SoundMath.Level(sound, loudness);
        }
    }
}
