using UnityEngine;

namespace CityGame.Ambience
{
    /// <summary>
    /// The sounds of the city around the cars, made in code: a door bell, a knock, church bell, gull, canal water, a rattling window and far
    /// traffic. Only numbers, so they are made on another thread and can be tested without a sound card. The same every time (own random numbers).
    /// </summary>
    public static class AmbienceSynth
    {
        public const int Rate = 22050;

        /// <summary>How much of the end is mixed into the start of a loop, in seconds.</summary>
        private const float Seam = 0.5f;

        private static readonly float[] BellParts = { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.74f, 3.76f };
        private static readonly float[] BellLoud = { 0.55f, 0.8f, 0.6f, 0.3f, 0.7f, 0.3f, 0.15f };
        private static readonly float[] BellFade = { 0.35f, 0.5f, 0.7f, 0.9f, 1.1f, 1.9f, 2.8f };

        /// <summary>A tired electric door bell: a buzzing "dring".</summary>
        public static float[] DoorBell()
        {
            return Make(1.1f, t =>
            {
                float on = t < 0.75f ? 1f : Mathf.Exp(-(t - 0.75f) * 16f);
                float hits = Mathf.Exp(-(t * 22f % 1f) * 2.4f);
                return 0.55f * on * hits * (Sine(1480f, t) + 0.6f * Sine(2210f, t) + 0.35f * Sine(3170f, t)) * 0.6f;
            });
        }

        /// <summary>Three knuckles on a hollow door.</summary>
        public static float[] Knock()
        {
            uint seed = 77;
            return Make(0.95f, t =>
            {
                float at = t < 0.24f ? t : t < 0.48f ? t - 0.24f : t - 0.48f;
                float body = Mathf.Exp(-at * 34f) * (Sine(118f, at) + 0.7f * Sine(196f, at) + 0.4f * Sine(331f, at));
                return 0.62f * (body + 0.35f * Mathf.Exp(-at * 240f) * Noise(ref seed)) * Mathf.Min(1f, at * 900f);
            });
        }

        /// <summary>One stroke of a church bell.</summary>
        public static float[] ChurchBell()
        {
            return Make(4.5f, t =>
            {
                float sum = 0f;
                for (int i = 0; i < BellParts.Length; i++)
                {
                    sum += BellLoud[i] * Mathf.Exp(-t * BellFade[i]) * Sine(294f * BellParts[i], t);
                }
                return 0.27f * sum * Mathf.Min(1f, t * 400f) * Mathf.Clamp01((4.5f - t) * 2f);
            });
        }

        /// <summary>A gull: a few falling cries, each with its overtones. The variant changes how many and how high.</summary>
        public static float[] Gull(int variant)
        {
            int cries = 2 + variant % 3;
            float pitch = 1f + 0.09f * (variant % 4 - 1.5f);
            float length = 0.34f - 0.03f * (variant % 2);
            float[] data = new float[(int)((cries * 0.42f + 0.2f) * Rate)];
            uint seed = 5u + (uint)variant;
            for (int c = 0; c < cries; c++)
            {
                int start = (int)(c * 0.42f * Rate);
                float phase = 0f;
                float loud = c == 0 ? 0.7f : 1f - c * 0.13f;
                for (int i = 0; i < length * Rate && start + i < data.Length; i++)
                {
                    float p = i / (length * Rate);
                    float hertz = pitch * (p < 0.18f ? Mathf.Lerp(950f, 1650f, p / 0.18f) : Mathf.Lerp(1650f, 980f, (p - 0.18f) / 0.82f));
                    phase += hertz / Rate;
                    float w = 2f * Mathf.PI * phase;
                    float voice = Mathf.Sin(w) + 0.55f * Mathf.Sin(2f * w) + 0.3f * Mathf.Sin(3f * w) + 0.12f * Noise(ref seed);
                    data[start + i] += 0.3f * loud * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * p)), 0.6f) * voice;
                }
            }
            return data;
        }

        /// <summary>Canal water against the quay: soft noise that swells, with little plops. A loop.</summary>
        public static float[] Water()
        {
            uint seed = 911;
            float slow = 0f;
            float fast = 0f;
            float plop = 1f;
            float plopHertz = 400f;
            return Loop(9f, t =>
            {
                float n = Noise(ref seed);
                fast += (n - fast) * 0.22f;
                slow += (fast - slow) * 0.03f;
                float swell = 0.6f + 0.25f * Mathf.Sin(t * 1.4f) + 0.15f * Mathf.Sin(t * 3.7f + 1f);
                plop += 1f / Rate;
                if (plop > 0.35f && Noise(ref seed) > 0.99985f)
                {
                    plop = 0f;
                    plopHertz = 420f + 260f * Noise(ref seed);
                }
                float drop = plop < 0.09f ? Mathf.Sin(Mathf.PI * plop / 0.09f) * Mathf.Sin(2f * Mathf.PI * (plopHertz + 3500f * plop) * plop) : 0f;
                return (fast - slow) * 0.5f * swell + 0.12f * drop;
            });
        }

        /// <summary>A loose window in its frame.</summary>
        public static float[] Rattle()
        {
            uint seed = 31;
            float next = 0f;
            float since = 1f;
            float loud = 0f;
            return Make(1.6f, t =>
            {
                since += 1f / Rate;
                if (t >= next && t < 1.4f)
                {
                    since = 0f;
                    loud = Mathf.Sin(Mathf.PI * t / 1.5f) * (0.6f + 0.4f * Noise(ref seed));
                    next = t + 0.05f + 0.03f * Noise(ref seed);
                }
                return 0.5f * loud * Mathf.Exp(-since * 150f) * (Sine(740f, since) + 0.6f * Sine(1390f, since) + 0.4f * Noise(ref seed));
            });
        }

        /// <summary>Tyres and engines far away: a low, even rush. A loop.</summary>
        public static float[] Traffic()
        {
            uint seed = 4242;
            float a = 0f;
            float b = 0f;
            float c = 0f;
            return Loop(6f, t =>
            {
                float n = Noise(ref seed);
                a += (n - a) * 0.09f;
                b += (a - b) * 0.09f;
                c += (b - c) * 0.004f;
                return (b - c) * 2.4f;
            });
        }

        // ---------------------------------------------------------------- tools

        public static float Sine(float hertz, float t)
        {
            return Mathf.Sin(2f * Mathf.PI * (hertz * t % 1f));
        }

        /// <summary>-1..1, the same row of numbers for the same seed.</summary>
        public static float Noise(ref uint seed)
        {
            seed = seed * 1664525u + 1013904223u;
            return (seed >> 8) / 8388607.5f - 1f;
        }

        public static float[] Make(float seconds, System.Func<float, float> wave)
        {
            float[] data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            }
            return data;
        }

        /// <summary>Plays on for a moment past the end and fades that into the start, so that the loop has no click.</summary>
        private static float[] Loop(float seconds, System.Func<float, float> wave)
        {
            int count = (int)(seconds * Rate);
            int seam = (int)(Seam * Rate);
            float[] raw = Make(seconds + Seam, wave);
            float[] data = new float[count];
            System.Array.Copy(raw, data, count);
            for (int i = 0; i < seam; i++)
            {
                float k = i / (float)seam;
                data[i] = raw[i] * Mathf.Sqrt(k) + raw[count + i] * Mathf.Sqrt(1f - k);
            }
            return data;
        }
    }
}
