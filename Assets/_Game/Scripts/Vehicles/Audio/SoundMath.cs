using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The tools all car sounds are made with. Only numbers, so they run on any thread. A loop is always a whole number of periods long and
    /// every filter first runs through it once to settle, so its end fits its beginning and no click is heard.
    /// </summary>
    public static class SoundMath
    {
        public const int Rate = 22050;
        private const float Turn = 2f * Mathf.PI;

        public static float[] Noise(int count, int seed)
        {
            System.Random random = new System.Random(seed);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                data[i] = (float)(random.NextDouble() * 2d - 1d);
            }
            return data;
        }

        /// <summary>A sine that fits a whole number of times into a loop of this length, as near as it gets to the wanted tone.</summary>
        public static void AddTone(float[] data, float hz, float gain, float phase = 0f)
        {
            double step = Math.Max(1d, Math.Round((double)hz * data.Length / Rate)) / data.Length;
            for (int i = 0; i < data.Length; i++)
            {
                data[i] += gain * (float)Math.Sin(2d * Math.PI * (step * i + phase));
            }
        }

        /// <summary>One-pole low-pass, 6 dB per octave.</summary>
        public static void LowPass(float[] data, float hz, bool loop)
        {
            float k = 1f - Mathf.Exp(-Turn * hz / Rate);
            float y = Settled(data, k, loop);
            for (int i = 0; i < data.Length; i++)
            {
                y += (data[i] - y) * k;
                data[i] = y;
            }
        }

        public static void HighPass(float[] data, float hz, bool loop)
        {
            float k = 1f - Mathf.Exp(-Turn * hz / Rate);
            float y = Settled(data, k, loop);
            for (int i = 0; i < data.Length; i++)
            {
                y += (data[i] - y) * k;
                data[i] -= y;
            }
        }

        /// <summary>Where the filter stands at the end of a loop, so it can start there.</summary>
        private static float Settled(float[] data, float k, bool loop)
        {
            float y = 0f;
            for (int i = 0; loop && i < data.Length; i++)
            {
                y += (data[i] - y) * k;
            }
            return y;
        }

        /// <summary>Adds what a tube or panel that rings at one tone makes of the source. A larger ring sounds longer and purer.</summary>
        public static void AddRing(float[] source, float[] into, float hz, float ring, float gain, bool loop)
        {
            // Two poles just inside the circle.
            float r = Mathf.Exp(-Mathf.PI * hz / (Mathf.Max(0.5f, ring) * Rate));
            float a1 = 2f * r * Mathf.Cos(Turn * hz / Rate);
            float a2 = -r * r;
            // The gain is how much stronger that one tone gets, the same for low and high tones.
            float scale = gain * (1f - r) * 2f * Mathf.Sin(Turn * hz / Rate);
            float y1 = 0f;
            float y2 = 0f;
            for (int i = 0; loop && i < source.Length; i++)
            {
                float y = source[i] + a1 * y1 + a2 * y2;
                y2 = y1;
                y1 = y;
            }
            for (int i = 0; i < source.Length; i++)
            {
                float y = source[i] + a1 * y1 + a2 * y2;
                y2 = y1;
                y1 = y;
                into[i] += scale * y;
            }
        }

        /// <summary>Soft clipping: more of it sounds rougher.</summary>
        public static void Drive(float[] data, float amount)
        {
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (float)Math.Tanh(data[i] * amount);
            }
        }

        /// <summary>Takes out the constant part and makes it as loud as wanted on average, but never over the peak.</summary>
        public static float[] Level(float[] data, float loudness, float peak = 0.9f)
        {
            double sum = 0d;
            for (int i = 0; i < data.Length; i++)
            {
                sum += data[i];
            }
            float middle = (float)(sum / data.Length);
            double square = 0d;
            float top = 1e-6f;
            for (int i = 0; i < data.Length; i++)
            {
                data[i] -= middle;
                square += data[i] * data[i];
                top = Mathf.Max(top, Mathf.Abs(data[i]));
            }
            float gain = Mathf.Min(loudness / Mathf.Max(1e-6f, (float)Math.Sqrt(square / data.Length)), peak / top);
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= gain;
            }
            return data;
        }

        /// <summary>For a sound that plays once: starts and ends in silence.</summary>
        public static float[] Edges(float[] data, float inSeconds, float outSeconds)
        {
            int start = Mathf.Max(1, (int)(inSeconds * Rate));
            int end = Mathf.Max(1, (int)(outSeconds * Rate));
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= Mathf.Min(1f, i / (float)start) * Mathf.Min(1f, (data.Length - 1 - i) / (float)end);
            }
            return data;
        }

        // ---------------------------------------------------------------- for the tests

        public static float Peak(float[] data)
        {
            float top = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                top = Mathf.Max(top, Mathf.Abs(data[i]));
            }
            return top;
        }

        public static float Loudness(float[] data)
        {
            double square = 0d;
            for (int i = 0; i < data.Length; i++)
            {
                square += data[i] * data[i];
            }
            return (float)Math.Sqrt(square / data.Length);
        }

        public static bool IsSound(float[] data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                if (float.IsNaN(data[i]) || float.IsInfinity(data[i]))
                {
                    return false;
                }
            }
            return data.Length > 0;
        }

        /// <summary>The step from the last sample back to the first, compared with the largest step inside: over 1 would be heard as a click.</summary>
        public static float Seam(float[] data)
        {
            float most = 1e-6f;
            for (int i = 1; i < data.Length; i++)
            {
                most = Mathf.Max(most, Mathf.Abs(data[i] - data[i - 1]));
            }
            return Mathf.Abs(data[0] - data[data.Length - 1]) / most;
        }
    }
}
