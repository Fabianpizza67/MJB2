using CityGame.Audio;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>The sounds of the boats, made from numbers: two engines, water along the hull, an oar, a bump, and the chain of an anchor.</summary>
    public static class BoatSounds
    {
        private static AudioClip outboard;
        private static AudioClip diesel;
        private static AudioClip rush;
        private static AudioClip oar;
        private static AudioClip slap;
        private static AudioClip bump;
        private static AudioClip chain;

        public static AudioClip Outboard => outboard != null ? outboard : outboard = Clip("Outboard", OutboardSamples());
        public static AudioClip Diesel => diesel != null ? diesel : diesel = Clip("BoatDiesel", DieselSamples());
        public static AudioClip Rush => rush != null ? rush : rush = Clip("BoatWater", RushSamples());
        public static AudioClip Oar => oar != null ? oar : oar = Clip("Oar", SplashSamples(0.55f, 1500f, 81, 5.5f));
        public static AudioClip Slap => slap != null ? slap : slap = Clip("BowSlap", SplashSamples(0.7f, 700f, 82, 7f));
        public static AudioClip Bump => bump != null ? bump : bump = Clip("BoatBump", BumpSamples());
        public static AudioClip Chain => chain != null ? chain : chain = Clip("AnchorChain", ChainSamples());

        private static AudioClip Clip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SoundMath.Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>One second that repeats without a seam: a two stroke buzz with some air in it.</summary>
        public static float[] OutboardSamples()
        {
            float[] data = SoundMath.Noise(SoundMath.Rate, 83);
            SoundMath.LowPass(data, 900f, true);
            SoundMath.Level(data, 0.07f);
            float[] tones = { 62f, 124f, 186f, 248f, 372f, 620f, 992f };
            float[] gains = { 0.22f, 0.3f, 0.16f, 0.14f, 0.09f, 0.05f, 0.025f };
            for (int i = 0; i < tones.Length; i++)
            {
                SoundMath.AddTone(data, tones[i], gains[i], i * 1.7f);
            }
            SoundMath.Drive(data, 1.8f);
            return SoundMath.Level(data, 0.16f);
        }

        /// <summary>One second that repeats: slow heavy strokes.</summary>
        public static float[] DieselSamples()
        {
            int n = SoundMath.Rate;
            float[] data = SoundMath.Noise(n, 84);
            SoundMath.LowPass(data, 520f, true);
            const float strokes = 14f;
            for (int i = 0; i < n; i++)
            {
                float part = Mathf.Repeat(i / (float)n * strokes, 1f);
                data[i] *= 0.25f + 1.2f * Mathf.Exp(-part * 5f) * Mathf.Clamp01(part * 25f);
            }
            SoundMath.Level(data, 0.1f);
            float[] tones = { 28f, 42f, 56f, 84f, 168f };
            float[] gains = { 0.16f, 0.2f, 0.18f, 0.1f, 0.04f };
            for (int i = 0; i < tones.Length; i++)
            {
                SoundMath.AddTone(data, tones[i], gains[i], i * 1.1f);
            }
            return SoundMath.Level(data, 0.17f);
        }

        /// <summary>Two seconds that repeat: water along a hull, with a slow swell in it.</summary>
        public static float[] RushSamples()
        {
            int n = SoundMath.Rate * 2;
            float[] data = SoundMath.Noise(n, 85);
            SoundMath.LowPass(data, 2600f, true);
            SoundMath.HighPass(data, 240f, true);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n * 2f * Mathf.PI;
                data[i] *= 0.75f + 0.17f * Mathf.Sin(t * 2f) + 0.1f * Mathf.Sin(t * 5f + 1f);
            }
            return SoundMath.Level(data, 0.13f);
        }

        private static float[] SplashSamples(float seconds, float hz, int seed, float fade)
        {
            int n = (int)(SoundMath.Rate * seconds);
            float[] data = SoundMath.Noise(n, seed);
            SoundMath.LowPass(data, hz * 2.2f, false);
            SoundMath.HighPass(data, hz * 0.25f, false);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SoundMath.Rate;
                data[i] *= Mathf.Clamp01(t * 40f) * Mathf.Exp(-t * fade) * (1f + 0.5f * Mathf.Sin(t * 70f) * Mathf.Exp(-t * 9f));
            }
            return SoundMath.Edges(SoundMath.Level(data, 0.13f), 0.004f, 0.08f);
        }

        /// <summary>A hollow knock of the hull.</summary>
        private static float[] BumpSamples()
        {
            int n = (int)(SoundMath.Rate * 0.6f);
            float[] data = SoundMath.Noise(n, 86);
            SoundMath.LowPass(data, 800f, false);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SoundMath.Rate;
                data[i] = data[i] * Mathf.Exp(-t * 22f) + (Mathf.Sin(6.2832f * 74f * t) + 0.5f * Mathf.Sin(6.2832f * 131f * t)) * Mathf.Exp(-t * 11f) * 0.8f;
            }
            return SoundMath.Edges(SoundMath.Level(data, 0.18f), 0.002f, 0.08f);
        }

        /// <summary>Links that run over the bow, slower and slower, and at the end the water.</summary>
        private static float[] ChainSamples()
        {
            int n = (int)(SoundMath.Rate * 2.4f);
            float[] data = new float[n];
            float[] noise = SoundMath.Noise(n, 87);
            SoundMath.HighPass(noise, 900f, false);
            float next = 0f;
            float gap = 0.035f;
            float since = 1f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SoundMath.Rate;
                if (t >= next && t < 1.9f)
                {
                    since = 0f;
                    next = t + gap;
                    gap *= 1.022f;
                }
                since += 1f / SoundMath.Rate;
                data[i] = (noise[i] * 0.5f + Mathf.Sin(6.2832f * 2150f * since) * 0.3f + Mathf.Sin(6.2832f * 3370f * since) * 0.2f) * Mathf.Exp(-since * 85f);
            }
            return SoundMath.Edges(SoundMath.Level(data, 0.09f), 0.005f, 0.1f);
        }
    }

    /// <summary>What one boat sounds like at this moment.</summary>
    public sealed class BoatVoice
    {
        private readonly GameObject owner;
        private readonly BoatSpec spec;
        private readonly CarLoop engine;
        private readonly CarLoop water;
        private AudioSource once;
        private float revs;

        public BoatVoice(GameObject owner, BoatSpec spec)
        {
            this.owner = owner;
            this.spec = spec;
            engine = spec.UsesFuel ? new CarLoop(owner, 4f, spec.walkers > 0 ? 70f : 95f, 85) : null;
            water = new CarLoop(owner, 3f, 40f, 110);
        }

        /// <param name="wanted">0 is off, else how fast the engine turns, up to 1.</param>
        public void Move(float wanted, float speed, bool mine, float dt)
        {
            float part = Mathf.Clamp01(Mathf.Abs(speed) / spec.topSpeed);
            water.Play(BoatSounds.Rush, Mathf.Clamp01(Mathf.Abs(speed) / 5f) * (spec.UsesFuel ? 0.5f : 0.3f) * GameAudio.Gain(SoundGroup.Effects), 0.8f + 0.45f * part);
            if (engine == null)
            {
                return;
            }
            revs = Mathf.MoveTowards(revs, wanted, dt * (wanted > revs ? 0.9f : 1.3f));
            bool big = spec.walkers > 0;
            float loud = revs <= 0.01f ? 0f : (big ? 0.2f + 0.3f * revs : 0.16f + 0.42f * revs) * GameAudio.Gain(mine ? SoundGroup.OwnEngine : SoundGroup.OtherEngines);
            engine.Play(big ? BoatSounds.Diesel : BoatSounds.Outboard, loud, big ? 0.7f + 0.75f * revs : 0.6f + 1.25f * revs);
        }

        public void Once(AudioClip clip, float volume)
        {
            if (once == null)
            {
                once = CarLoop.Make(owner, false, 4f, 60f, 95);
            }
            once.PlayOneShot(clip, volume * GameAudio.Gain(SoundGroup.Effects));
        }
    }
}
