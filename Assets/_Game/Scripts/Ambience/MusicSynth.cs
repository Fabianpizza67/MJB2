using UnityEngine;

namespace CityGame.Ambience
{
    /// <summary>
    /// Two pieces of music made in code, so there is nothing to license: slow cafe music (soft piano, bass, a brush) and a lighter tune for the
    /// shop. Every note is added to the loop with its tail running over the end into the start, so it repeats without a break.
    /// </summary>
    public static class MusicSynth
    {
        private const int Rate = AmbienceSynth.Rate;

        // Chords as half tones above the A of 110 Hz, and the bass note of each.
        private static readonly int[][] CafeChords =
        {
            new[] { 15, 19, 22, 26 }, new[] { 12, 15, 19, 22 }, new[] { 17, 20, 24, 27 }, new[] { 10, 14, 20, 24 },
            new[] { 15, 19, 22, 26 }, new[] { 12, 16, 22, 25 }, new[] { 17, 20, 24, 27 }, new[] { 10, 14, 17, 20 }
        };

        private static readonly int[] CafeBass = { 3, 0, 5, -2, 3, 0, 5, -2 };

        private static readonly int[] CafeTune =
        {
            34, -1, 31, 34, -1, 38, -1, 36, 34, -1, -1, 31, 27, -1, -1, -1, 32, -1, 29, 32, -1, 36, -1, 34, 32, -1, 29, -1, 26, -1, -1, -1,
            31, -1, 34, -1, 38, -1, 39, 38, 37, -1, 34, -1, 31, -1, -1, -1, 32, -1, 36, -1, 39, -1, 36, 32, 34, -1, -1, 32, 29, -1, -1, -1
        };

        private static readonly int[][] ShopChords = { new[] { 12, 16, 19 }, new[] { 9, 12, 16 }, new[] { 5, 9, 12 }, new[] { 7, 11, 14 } };

        private static readonly int[] ShopTune =
        {
            28, 31, -1, 28, 36, -1, 31, -1, 28, 24, -1, 28, 33, -1, -1, -1, 29, 33, -1, 29, 36, -1, 33, -1, 31, 29, -1, 26, 23, -1, -1, -1
        };

        /// <summary>About 45 seconds.</summary>
        public static float[] Cafe()
        {
            const float beat = 60f / 86f;
            const int bars = 16;
            float[] data = new float[(int)(bars * 4 * beat * Rate)];
            uint seed = 19;
            for (int bar = 0; bar < bars; bar++)
            {
                float start = bar * 4f * beat;
                int[] chord = CafeChords[bar % 8];
                for (int n = 0; n < chord.Length; n++)
                {
                    Piano(data, start + n * 0.018f, chord[n], 0.085f, 1.6f);
                    Piano(data, start + (1.66f + 0.01f * n) * beat, chord[n], 0.055f, 2.6f);
                }
                Bass(data, start, CafeBass[bar % 8], 0.2f);
                Bass(data, start + 2f * beat, CafeBass[bar % 8] + 7, 0.15f);
                for (int eighth = 0; eighth < 8; eighth++)
                {
                    float swing = eighth % 2 == 1 ? 0.16f * beat : 0f;
                    float at = start + eighth * 0.5f * beat + swing;
                    Brush(data, at, eighth % 4 == 2 ? 0.05f : 0.022f, eighth % 4 == 2 ? 22f : 48f, ref seed);
                    // The tune plays in the second half; the first half is only the chords.
                    int note = bar >= 8 ? CafeTune[(bar - 8) * 8 + eighth] : -1;
                    if (note >= 0)
                    {
                        Piano(data, at, note, 0.12f, 1.9f);
                    }
                }
            }
            return Finish(data);
        }

        /// <summary>About 30 seconds.</summary>
        public static float[] Shop()
        {
            const float beat = 60f / 108f;
            const int bars = 12;
            float[] data = new float[(int)(bars * 4 * beat * Rate)];
            uint seed = 23;
            for (int bar = 0; bar < bars; bar++)
            {
                float start = bar * 4f * beat;
                int[] chord = ShopChords[bar % 4];
                Bass(data, start, chord[0] - 12, 0.2f);
                Bass(data, start + 2.5f * beat, chord[0] - 12, 0.14f);
                for (int eighth = 0; eighth < 8; eighth++)
                {
                    float at = start + eighth * 0.5f * beat;
                    Pluck(data, at, chord[eighth % 3] + (eighth == 3 || eighth == 7 ? 12 : 0), 0.09f);
                    Brush(data, at, eighth % 2 == 0 ? 0.012f : 0.026f, 60f, ref seed);
                    int note = bar >= 4 ? ShopTune[(bar - 4) % 4 * 8 + eighth] : -1;
                    if (note >= 0)
                    {
                        Pluck(data, at, note, 0.13f);
                    }
                }
            }
            return Finish(data);
        }

        private static float Hertz(int note)
        {
            return 110f * Mathf.Pow(2f, note / 12f);
        }

        /// <summary>A soft electric piano.</summary>
        private static void Piano(float[] data, float at, int note, float loud, float fade)
        {
            float hertz = Hertz(note);
            Note(data, at, 3.4f, t => loud * Mathf.Min(1f, t * 140f) * Mathf.Exp(-t * fade)
                * (AmbienceSynth.Sine(hertz, t) + 0.35f * Mathf.Exp(-t * 3f) * AmbienceSynth.Sine(2f * hertz, t) + 0.12f * Mathf.Exp(-t * 9f) * AmbienceSynth.Sine(5f * hertz, t)));
        }

        private static void Bass(float[] data, float at, int note, float loud)
        {
            float hertz = Hertz(note);
            Note(data, at, 1.6f, t => loud * Mathf.Min(1f, t * 90f) * Mathf.Exp(-t * 2.4f) * (AmbienceSynth.Sine(hertz, t) + 0.4f * AmbienceSynth.Sine(2f * hertz, t)));
        }

        private static void Pluck(float[] data, float at, int note, float loud)
        {
            float hertz = Hertz(note);
            Note(data, at, 1.2f, t => loud * Mathf.Min(1f, t * 500f) * Mathf.Exp(-t * 5.5f)
                * (AmbienceSynth.Sine(hertz, t) + 0.5f * Mathf.Exp(-t * 8f) * AmbienceSynth.Sine(3f * hertz, t)));
        }

        private static void Brush(float[] data, float at, float loud, float fade, ref uint seed)
        {
            int start = (int)(at * Rate);
            float before = 0f;
            for (int i = 0; i < Rate / 6; i++)
            {
                float n = AmbienceSynth.Noise(ref seed);
                data[(start + i) % data.Length] += loud * Mathf.Exp(-i / (float)Rate * fade) * (n - before);
                before = n;
            }
        }

        private static void Note(float[] data, float at, float seconds, System.Func<float, float> wave)
        {
            int start = (int)(at * Rate);
            int count = (int)(seconds * Rate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                data[(start + i) % data.Length] += wave(t) * Mathf.Clamp01((seconds - t) * 20f);
            }
        }

        /// <summary>The loudest moment at 0.8, so both pieces are equally loud and never clip.</summary>
        private static float[] Finish(float[] data)
        {
            float most = 0.001f;
            for (int i = 0; i < data.Length; i++)
            {
                most = Mathf.Max(most, Mathf.Abs(data[i]));
            }
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= 0.8f / most;
            }
            return data;
        }
    }
}
