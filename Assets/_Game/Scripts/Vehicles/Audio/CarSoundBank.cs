using System;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Every car sound that is not an engine loop. The order is the order of <see cref="CarSoundBank"/>'s recipes.</summary>
    public enum CarSound
    {
        StartSmall, StartBig, StopSmall, StopBig, Stall, ElectricOn, ElectricOff, CrackleA, CrackleB, CrackleC, BlowOff,
        Bump, CrashLight, CrashHeavy, CrashHeavyB, Glass, PartOff, RollThump,
        HandbrakeOn, HandbrakeOff, Click, TickOn, TickOff, DoorOpen, DoorShutThin, DoorShutSolid, Chirp,
        // From here on they repeat.
        Turbo, MotorSmall, MotorBig, Squeal, RoadSmooth, RoadRough, RoadGrass, WindShut, WindOpen, Scrape,
        HornCheap, HornMid, HornTop, HornSuper, HornPolice, TwoTone, Wail,
        Count
    }

    /// <summary>All samples, before they are sounds Unity can play.</summary>
    public sealed class CarSoundData
    {
        public readonly float[][] effects = new float[(int)CarSound.Count][];
        /// <summary>Per engine kind and step: as heard outside, and inside with the windows shut. Null for electric cars.</summary>
        public readonly float[][] outside = new float[CarSoundBank.EngineLoops][];
        public readonly float[][] cabin = new float[CarSoundBank.EngineLoops][];
        public readonly int[] length = new int[CarSoundBank.EngineLoops];
        public readonly float[] rpm = new float[CarSoundBank.EngineLoops];
        public float milliseconds;
    }

    /// <summary>
    /// The car sounds of this game, all made in code: no audio files. They are made once on the other processor cores when the first car
    /// appears (well under two seconds), then turned into clips a few per frame. Until then cars are silent. Mono, 22 kHz.
    /// </summary>
    public static class CarSoundBank
    {
        public const int EngineLoops = (int)EngineKind.Count * EngineSynth.Steps;
        private const int ClipsPerFrame = 6;

        private static readonly Func<float[]>[] Recipes =
        {
            () => EffectSynth.Start(false), () => EffectSynth.Start(true), () => EffectSynth.Stop(false), () => EffectSynth.Stop(true), EffectSynth.Stall,
            () => EffectSynth.Electric(true), () => EffectSynth.Electric(false), () => EffectSynth.Crackle(11), () => EffectSynth.Crackle(13), () => EffectSynth.Crackle(17), EffectSynth.BlowOff,
            EffectSynth.Bump, () => EffectSynth.Crash(false, 201), () => EffectSynth.Crash(true, 202), () => EffectSynth.Crash(true, 207), EffectSynth.Glass, EffectSynth.PartOff, EffectSynth.RollThump,
            () => EffectSynth.Handbrake(true), () => EffectSynth.Handbrake(false), EffectSynth.Click, () => EffectSynth.Tick(true), () => EffectSynth.Tick(false),
            EffectSynth.DoorOpen, () => EffectSynth.DoorShut(false), () => EffectSynth.DoorShut(true), EffectSynth.Chirp,
            EffectSynth.Turbo, () => EngineSynth.Motor(false, 301), () => EngineSynth.Motor(true, 302), EffectSynth.Squeal, EffectSynth.RoadSmooth, EffectSynth.RoadRough, EffectSynth.RoadGrass,
            EffectSynth.WindShut, EffectSynth.WindOpen, EffectSynth.Scrape,
            () => EffectSynth.Horn(new[] { 440f }, 5000f), () => EffectSynth.Horn(new[] { 410f, 516f }, 4500f), () => EffectSynth.Horn(new[] { 330f, 416f, 494f }, 3600f),
            () => EffectSynth.Horn(new[] { 296f, 372f }, 6000f), () => EffectSynth.Horn(new[] { 370f, 466f }, 4000f), EffectSynth.TwoTone, EffectSynth.Wail
        };

        private static Task<CarSoundData> work;
        private static CarSoundData data;
        private static AudioClip[] effects;
        private static AudioClip[] outside;
        private static AudioClip[] cabin;
        private static int made;

        public static bool Ready { get; private set; }

        /// <summary>Seconds from the first car to everything ready, and the milliseconds of work in it (tests, performance notes).</summary>
        public static float ReadyAfter { get; private set; }
        public static float WorkMilliseconds { get; private set; }

        private static float askedAt;

        /// <summary>Entering Play mode again without reloading the code: the clips of last time are gone.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear()
        {
            work = null;
            data = null;
            effects = outside = cabin = null;
            made = 0;
            Ready = false;
        }

        public static bool Repeats(CarSound sound)
        {
            return sound >= CarSound.Turbo;
        }

        /// <summary>Starts the work on other cores. Safe to call for every car.</summary>
        public static void Warm()
        {
            if (work != null)
            {
                return;
            }
            askedAt = Time.realtimeSinceStartup;
            int threads = Mathf.Clamp(SystemInfo.processorCount - 2, 1, 6);
            work = Task.Run(() => Bake(threads));
        }

        /// <summary>Makes all samples. Runs on any thread.</summary>
        public static CarSoundData Bake(int threads)
        {
            Stopwatch watch = Stopwatch.StartNew();
            CarSoundData all = new CarSoundData();
            Parallel.For(0, Recipes.Length + EngineLoops, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, threads) }, job =>
            {
                if (job < Recipes.Length)
                {
                    all.effects[job] = Recipes[job]();
                    return;
                }
                int loop = job - Recipes.Length;
                EngineVoice voice = EngineVoices.Of((EngineKind)(loop / EngineSynth.Steps));
                if (voice.HasEngine)
                {
                    all.outside[loop] = EngineSynth.Loop(voice, loop % EngineSynth.Steps, 1000 + loop * 7, out all.rpm[loop]);
                    all.length[loop] = all.outside[loop].Length;
                    all.cabin[loop] = EngineSynth.Cabin(all.outside[loop]);
                }
            });
            all.milliseconds = (float)watch.Elapsed.TotalMilliseconds;
            return all;
        }

        /// <summary>Main thread, once per frame while not ready: a few clips at a time, so nothing hitches.</summary>
        public static void Tick()
        {
            if (Ready || work == null || !work.IsCompleted)
            {
                return;
            }
            if (data == null)
            {
                // Throws here, with the real reason, if the work went wrong.
                data = work.GetAwaiter().GetResult();
                effects = new AudioClip[(int)CarSound.Count];
                outside = new AudioClip[EngineLoops];
                cabin = new AudioClip[EngineLoops];
                WorkMilliseconds = data.milliseconds;
            }
            int end = Mathf.Min(made + ClipsPerFrame, effects.Length + 2 * EngineLoops);
            for (; made < end; made++)
            {
                if (made < effects.Length)
                {
                    effects[made] = Clip("Car " + (CarSound)made, data.effects[made]);
                    continue;
                }
                int loop = made - effects.Length;
                bool inside = loop >= EngineLoops;
                loop %= EngineLoops;
                string name = "Car " + (EngineKind)(loop / EngineSynth.Steps) + " " + Mathf.RoundToInt(data.rpm[loop]) + (inside ? " cabin" : string.Empty);
                (inside ? cabin : outside)[loop] = Clip(name, inside ? data.cabin[loop] : data.outside[loop]);
            }
            if (made == effects.Length + 2 * EngineLoops)
            {
                data.Forget();
                Ready = true;
                ReadyAfter = Time.realtimeSinceStartup - askedAt;
            }
        }

        private static AudioClip Clip(string name, float[] samples)
        {
            if (samples == null)
            {
                return null;
            }
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SoundMath.Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static void Forget(this CarSoundData all)
        {
            Array.Clear(all.effects, 0, all.effects.Length);
            Array.Clear(all.outside, 0, all.outside.Length);
            Array.Clear(all.cabin, 0, all.cabin.Length);
        }

        // ---------------------------------------------------------------- for the cars; only while Ready

        public static AudioClip Get(CarSound sound)
        {
            return effects[(int)sound];
        }

        public static AudioClip Engine(EngineKind kind, int step, bool inside)
        {
            return (inside ? cabin : outside)[(int)kind * EngineSynth.Steps + step];
        }

        public static int EngineLength(EngineKind kind, int step)
        {
            return data.length[(int)kind * EngineSynth.Steps + step];
        }

        public static float EngineRpm(EngineKind kind, int step)
        {
            return data.rpm[(int)kind * EngineSynth.Steps + step];
        }
    }
}
