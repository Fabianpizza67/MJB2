using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// All car sounds, made in code the first time a car is heard (no audio files): a combustion engine loop, an electric motor whine,
    /// a two-tone horn, an indicator tick, tyre squeal, a crash and a lock chirp, plus the seatbelt
    /// chime and the tune of a radio in somebody else's car (made when first needed). Mono, 22 kHz, about 0.8 MB in all.
    /// </summary>
    public static class VehicleSoundBank
    {
        public const int Rate = 22050;

        /// <summary>The engine loop's base firing frequency; the playing pitch is rpm-frequency / this.</summary>
        public const float EngineBaseHz = 40f;

        public const float WhineBaseHz = 220f;

        private static bool made;
        private static AudioClip engine;
        private static AudioClip whine;
        private static AudioClip horn;
        private static AudioClip tick;
        private static AudioClip squeal;
        private static AudioClip crash;
        private static AudioClip chirp;
        private static AudioClip chime;
        private static AudioClip music;

        public static AudioClip Engine { get { Make(); return engine; } }
        public static AudioClip Whine { get { Make(); return whine; } }
        public static AudioClip Horn { get { Make(); return horn; } }
        public static AudioClip Tick { get { Make(); return tick; } }
        public static AudioClip Squeal { get { Make(); return squeal; } }
        public static AudioClip Crash { get { Make(); return crash; } }
        public static AudioClip Chirp { get { Make(); return chirp; } }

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

        private static void Make()
        {
            if (made)
            {
                return;
            }
            made = true;
            Build();
        }

        private static void Build()
        {
            System.Random random = new System.Random(1234);
            engine = Loop("CarEngine", 1f, (t, i) => EngineSample(t, random));
            whine = Loop("CarWhine", 1f, (t, i) => 0.55f * Mathf.Sin(2f * Mathf.PI * WhineBaseHz * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * WhineBaseHz * 3f * t)
                + 0.05f * Noise(random));
            horn = Loop("CarHorn", 0.5f, (t, i) => 0.5f * Square(420f * t) + 0.45f * Square(526f * t));
            tick = Shot("CarTick", 0.03f, (t, i) => Noise(random) * Mathf.Exp(-t * 260f) + 0.6f * Mathf.Sin(2f * Mathf.PI * 2400f * t) * Mathf.Exp(-t * 300f));
            float squealPhase = 0f;
            squeal = Loop("CarSqueal", 1f, (t, i) =>
            {
                squealPhase += (1150f + 90f * Mathf.Sin(2f * Mathf.PI * 7f * t)) / Rate;
                return 0.45f * Mathf.Sin(2f * Mathf.PI * squealPhase) + 0.25f * Noise(random);
            });
            float low = 0f;
            crash = Shot("CarCrash", 0.7f, (t, i) =>
            {
                low += (Noise(random) - low) * 0.12f;
                float body = low * 3f * Mathf.Exp(-t * 7f);
                float glass = Noise(random) * 0.35f * Mathf.Exp(-t * 14f) * (Mathf.Sin(2f * Mathf.PI * 3100f * t) > 0.7f ? 1f : 0.3f);
                return body + glass;
            });
            chirp = Shot("CarChirp", 0.16f, (t, i) => 0.6f * Mathf.Sin(2f * Mathf.PI * (t < 0.07f ? 1900f : 2300f) * t) * (t < 0.07f || t > 0.09f ? 1f : 0f)
                * Mathf.Clamp01((0.16f - t) * 40f));
        }

        /// <summary>
        /// Firing pulses at <see cref="EngineBaseHz"/> with a few harmonics and a little roughness. The loop is a whole number of cycles
        /// long so it repeats without a click.
        /// </summary>
        private static float EngineSample(float t, System.Random random)
        {
            float phase = EngineBaseHz * t;
            float f = phase - Mathf.Floor(phase);
            float pulse = Mathf.Exp(-f * 9f) - 0.25f;
            float tone = 0.35f * Mathf.Sin(2f * Mathf.PI * phase) + 0.2f * Mathf.Sin(2f * Mathf.PI * phase * 2f) + 0.1f * Mathf.Sin(2f * Mathf.PI * phase * 0.5f);
            return 0.55f * pulse + tone + 0.06f * Noise(random);
        }

        private static float Square(float phase)
        {
            float f = phase - Mathf.Floor(phase);
            return f < 0.5f ? 0.6f : -0.6f;
        }

        private static float Noise(System.Random random)
        {
            return (float)(random.NextDouble() * 2.0 - 1.0);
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
