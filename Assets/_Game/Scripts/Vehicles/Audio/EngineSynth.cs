using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Makes the engine loops: a row of strokes, the pipes they ring in, and a version as heard inside with the windows shut.</summary>
    public static class EngineSynth
    {
        /// <summary>Loops per engine, from idle to the red line; the playing ones are at most one step away from the real speed.</summary>
        public const int Steps = 5;
        private const float Seconds = 0.8f;
        private const float Loudness = 0.2f;
        private const float CabinCutoff = 380f;
        private const float RingGain = 1.6f;

        /// <summary>The speed a step is meant for: every step is the same factor faster.</summary>
        public static float StepRpm(EngineVoice v, int step)
        {
            return v.idle * Mathf.Pow(v.redline / v.idle, step / (Steps - 1f));
        }

        /// <summary>A whole number of engine cycles (two turns each). The loop's exact speed differs a hair from the wanted one.</summary>
        public static float[] Loop(EngineVoice v, int step, int seed, out float rpm)
        {
            float cycle = 120f / StepRpm(v, step);
            int cycles = Mathf.Max(2, Mathf.CeilToInt(Seconds / cycle));
            int count = Mathf.RoundToInt(cycles * cycle * SoundMath.Rate);
            rpm = cycles * 120f * SoundMath.Rate / count;

            float[] strokes = Strokes(v, count, cycles, seed);
            float[] sound = new float[count];
            for (int i = 0; i < count; i++)
            {
                sound[i] = strokes[i] * 0.45f;
            }
            for (int i = 0; i < v.rings.Length; i++)
            {
                SoundMath.AddRing(strokes, sound, v.rings[i].x, v.rings[i].y, v.rings[i].z * RingGain, true);
            }
            SoundMath.LowPass(sound, v.bright * Mathf.Lerp(0.45f, 1f, step / (Steps - 1f)), true);
            SoundMath.HighPass(sound, v.deep, true);
            SoundMath.HighPass(sound, v.deep, true);
            SoundMath.Level(sound, 0.35f, 4f);
            SoundMath.Drive(sound, v.drive);
            return SoundMath.Level(sound, Loudness);
        }

        private static float[] Strokes(EngineVoice v, int count, int cycles, int seed)
        {
            float[] strokes = new float[count];
            float[] hiss = SoundMath.Noise(count, seed);
            System.Random random = new System.Random(seed + 1);
            float[] strength = new float[v.cylinders];
            float[] late = new float[v.cylinders];
            for (int k = 0; k < v.cylinders; k++)
            {
                strength[k] = 1f + v.rough * (float)(random.NextDouble() * 2d - 1d);
                // Every second cylinder a little late: two banks that do not share an exhaust.
                late[k] = v.uneven * ((k & 1) == 0 ? -0.5f : 0.5f) * (k % 4 < 2 ? 1f : 0.6f);
            }
            double perCycle = count / (double)cycles;
            double perStroke = perCycle / v.cylinders;
            int length = Mathf.Min(count, (int)(perStroke * 1.8d));
            for (int c = 0; c < cycles; c++)
            {
                for (int k = 0; k < v.cylinders; k++)
                {
                    int start = (int)(c * perCycle + (k + late[k] + 0.5d) * perStroke);
                    float strong = strength[k] * (1f + 0.35f * v.rough * (float)(random.NextDouble() * 2d - 1d));
                    for (int i = 0; i < length; i++)
                    {
                        float x = (float)(i / perStroke);
                        int at = (start + i) % count;
                        strokes[at] += strong * (1f - Mathf.Exp(-x * 45f)) * Mathf.Exp(-x * v.sharp) * (1f + v.noise * hiss[at]);
                    }
                }
            }
            return strokes;
        }

        /// <summary>The same engine through the bulkhead: dull and full.</summary>
        public static float[] Cabin(float[] outside)
        {
            float[] dull = (float[])outside.Clone();
            SoundMath.LowPass(dull, CabinCutoff, true);
            SoundMath.LowPass(dull, CabinCutoff * 1.6f, true);
            SoundMath.HighPass(dull, 38f, true);
            return SoundMath.Level(dull, Loudness);
        }

        public const float MotorRpm = 6000f;

        /// <summary>An electric motor at <see cref="MotorRpm"/>: the magnets passing by, the gears and a little of the inverter.</summary>
        public static float[] Motor(bool big, int seed)
        {
            // Half a second is 50 turns of the motor.
            float[] sound = SoundMath.Noise(SoundMath.Rate / 2, seed);
            SoundMath.LowPass(sound, 900f, true);
            for (int i = 0; i < sound.Length; i++)
            {
                sound[i] *= 0.12f;
            }
            const float turns = MotorRpm / 60f;
            if (big)
            {
                SoundMath.AddTone(sound, turns, 0.4f);
                SoundMath.AddTone(sound, turns * 3f, 0.34f, 0.2f);
                SoundMath.AddTone(sound, turns * 6f, 0.5f, 0.4f);
                SoundMath.AddTone(sound, turns * 6.04f, 0.2f, 0.1f);
                SoundMath.AddTone(sound, turns * 12f, 0.22f, 0.7f);
                SoundMath.AddTone(sound, turns * 18f, 0.07f);
            }
            else
            {
                SoundMath.AddTone(sound, turns, 0.16f);
                SoundMath.AddTone(sound, turns * 2f, 0.2f, 0.3f);
                SoundMath.AddTone(sound, turns * 8f, 0.55f, 0.1f);
                SoundMath.AddTone(sound, turns * 8.06f, 0.25f, 0.6f);
                SoundMath.AddTone(sound, turns * 16f, 0.26f);
                SoundMath.AddTone(sound, turns * 24f, 0.13f, 0.5f);
            }
            return SoundMath.Level(sound, 0.16f);
        }

        /// <summary>An engine whose speed changes: starting up, shutting off, dying. Speed and loudness are asked for every moment.</summary>
        public static float[] Run(EngineVoice v, float seconds, int seed, Func<float, float> rpmAt, Func<float, float> loudAt)
        {
            int count = (int)(seconds * SoundMath.Rate);
            float[] strokes = new float[count];
            float[] hiss = SoundMath.Noise(count, seed);
            double phase = 0d;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SoundMath.Rate;
                phase += rpmAt(t) / 120d * v.cylinders / SoundMath.Rate;
                float x = (float)(phase - Math.Floor(phase));
                strokes[i] = (1f - Mathf.Exp(-x * 40f)) * Mathf.Exp(-x * v.sharp * 0.8f) * (1f + (v.noise + 0.2f) * hiss[i]) * loudAt(t);
            }
            float[] sound = new float[count];
            for (int i = 0; i < count; i++)
            {
                sound[i] = strokes[i] * 0.5f;
            }
            for (int i = 0; i < v.rings.Length; i++)
            {
                SoundMath.AddRing(strokes, sound, v.rings[i].x, v.rings[i].y, v.rings[i].z * RingGain, false);
            }
            SoundMath.LowPass(sound, v.bright * 0.7f, false);
            SoundMath.HighPass(sound, v.deep * 0.7f, false);
            return sound;
        }
    }
}
