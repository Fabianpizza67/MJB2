using CityGame.Core.EditorTools;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>The generated car sounds as numbers: seamless loops, no bad samples, never over full scale, made in time; and the sums that play them.</summary>
    public static class SelfTestsCarSound
    {
        private const float MostMilliseconds = 2000f;

        public static void Run()
        {
            Loops();
            Tones();
            Voices();
            Revs();
            Volumes();
            Caps();
            Network();
            Settings();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "car sound: " + what);
        }

        private static void Loops()
        {
            // One core only: the slowest it can be on this computer.
            CarSoundData data = CarSoundBank.Bake(1);
            Check(data.milliseconds < MostMilliseconds, "all sounds are made in " + Mathf.RoundToInt(data.milliseconds) + " ms on one core (under 2 seconds)");
            string bad = string.Empty;
            for (int i = 0; i < data.effects.Length; i++)
            {
                float[] s = data.effects[i];
                float most = CarSoundBank.Repeats((CarSound)i) ? 1f : 0.05f;
                if (!SoundMath.IsSound(s) || SoundMath.Peak(s) > 0.95f || SoundMath.Loudness(s) < 0.03f || SoundMath.Seam(s) > most)
                {
                    bad += " " + (CarSound)i;
                }
            }
            Check(data.effects.Length == (int)CarSound.Count && bad.Length == 0, data.effects.Length + " effects are clean, loud enough, never over full scale and repeat without a click" + bad);
            int loops = 0;
            for (int i = 0; i < CarSoundBank.EngineLoops; i++)
            {
                EngineVoice voice = EngineVoices.Of((EngineKind)(i / EngineSynth.Steps));
                if (!voice.HasEngine)
                {
                    bad += data.outside[i] != null ? " electric " + i : string.Empty;
                    continue;
                }
                foreach (float[] s in new[] { data.outside[i], data.cabin[i] })
                {
                    loops++;
                    if (!SoundMath.IsSound(s) || SoundMath.Peak(s) > 0.95f || Mathf.Abs(SoundMath.Loudness(s) - 0.2f) > 0.03f || SoundMath.Seam(s) > 1f)
                    {
                        bad += " " + (EngineKind)(i / EngineSynth.Steps) + "/" + i % EngineSynth.Steps;
                    }
                }
                // A whole number of turns, or the engine would limp once per loop.
                float cycles = data.length[i] * data.rpm[i] / (120f * SoundMath.Rate);
                if (Mathf.Abs(cycles - Mathf.Round(cycles)) > 0.01f || Mathf.Abs(data.rpm[i] / EngineSynth.StepRpm(voice, i % EngineSynth.Steps) - 1f) > 0.01f)
                {
                    bad += " turns " + i;
                }
            }
            Check(loops == 7 * EngineSynth.Steps * 2 && bad.Length == 0, loops + " engine loops are clean, equally loud, seamless and a whole number of turns long" + bad);
            float dull = Brightness(data.cabin[3]) / Brightness(data.outside[3]);
            Check(dull < 0.6f, "inside with the windows shut the engine is duller (" + dull.ToString("0.00") + " of the brightness outside)");
        }

        /// <summary>How strong a sound changes from sample to sample compared with its loudness: higher is brighter.</summary>
        private static float Brightness(float[] s)
        {
            double sum = 0d;
            for (int i = 1; i < s.Length; i++)
            {
                sum += (s[i] - s[i - 1]) * (s[i] - s[i - 1]);
            }
            return Mathf.Sqrt((float)(sum / s.Length)) / SoundMath.Loudness(s);
        }

        /// <summary>How much of one tone is in a sound.</summary>
        private static float Strength(float[] s, int from, int count, float hz)
        {
            double a = 0d;
            double b = 0d;
            for (int i = 0; i < count; i++)
            {
                double p = 2d * System.Math.PI * hz * i / SoundMath.Rate;
                a += s[from + i] * System.Math.Sin(p);
                b += s[from + i] * System.Math.Cos(p);
            }
            return (float)(System.Math.Sqrt(a * a + b * b) / count);
        }

        private static void Tones()
        {
            float[] siren = EffectSynth.TwoTone();
            int half = siren.Length / 2;
            Check(Strength(siren, 2000, 10000, 500f) > 5f * Strength(siren, 2000, 10000, 375f) && Strength(siren, half + 2000, 10000, 375f) > 5f * Strength(siren, half + 2000, 10000, 500f),
                "the siren has two tones in turn, a high and a low one");
            EngineVoice three = EngineVoices.Of(EngineKind.SmallPetrol);
            float[] loop = EngineSynth.Loop(three, 2, 5, out float rpm);
            float firing = rpm / 120f * three.cylinders;
            Check(Strength(loop, 0, loop.Length, firing) > 4f * Strength(loop, 0, loop.Length, firing * 1.41f), "an engine's deepest tone is how often its cylinders fire (" + firing.ToString("0") + " Hz at " + rpm.ToString("0") + " rpm)");
            string horns = string.Empty;
            foreach (VehicleTier tier in new[] { VehicleTier.Cheap, VehicleTier.Mid, VehicleTier.Top, VehicleTier.Super, VehicleTier.Police })
            {
                string name = CarSoundRules.HornOf(tier).ToString();
                Check(!horns.Contains(name), "the " + tier + " cars have their own horn");
                horns += name + " ";
            }
        }

        private static void Voices()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            int used = 0;
            foreach (VehicleModelConfig m in config.models)
            {
                if (m.IsWork)
                {
                    // They share the plain petrol engine; their low engine speed makes it a deep one.
                    continue;
                }
                EngineKind kind = EngineVoices.KindOf(m);
                EngineVoice v = EngineVoices.Of(kind);
                Check(v.HasEngine == (m.Energy != EnergyKind.Electric) && (v.motor != 0) == (m.Energy != EnergyKind.Petrol) && (used & (1 << (int)kind)) == 0,
                    m.id + " has a sound of its own that fits its drive (" + kind + ")");
                used |= 1 << (int)kind;
            }
            VehicleModelConfig unknown = JsonUtility.FromJson<VehicleModelConfig>(JsonUtility.ToJson(config.models[0]));
            unknown.id = "something_new";
            Check(EngineVoices.KindOf(unknown) == EngineKind.SmallPetrol, "a model nobody heard of sounds like its class");
        }

        private static void Revs()
        {
            EngineVoice v = EngineVoices.Of(EngineKind.SmoothPetrol);
            float lastPlace = -1f;
            bool rises = true;
            float widest = 1f;
            for (float rpm = v.idle; rpm <= v.redline; rpm += 25f)
            {
                int lower = CarSoundRules.Band(v, rpm, out float t);
                rises &= lower + t >= lastPlace && lower >= 0 && lower <= EngineSynth.Steps - 2 && t >= 0f && t <= 1f;
                lastPlace = lower + t;
                for (int s = 0; s < 2; s++)
                {
                    float loopRpm = EngineSynth.StepRpm(v, lower + s);
                    float pitch = CarSoundRules.Pitch(rpm, loopRpm);
                    rises &= Mathf.Abs(pitch * loopRpm - rpm) < 1f;
                    widest = Mathf.Max(widest, Mathf.Max(pitch, 1f / pitch));
                }
            }
            Check(rises && widest < 1.75f, "every engine speed plays at exactly its own pitch, from loops at most " + widest.ToString("0.00") + " times off");
            Check(CarSoundRules.Band(v, 0f, out float low) == 0 && low == 0f && CarSoundRules.Band(v, 20000f, out float high) == EngineSynth.Steps - 2 && high == 1f, "below idle and over the red line it stays at the last loop");
            bool equal = true;
            for (float t = 0f; t <= 1f; t += 0.1f)
            {
                float a = CarSoundRules.FadeOut(t);
                float b = CarSoundRules.FadeIn(t);
                equal &= Mathf.Abs(a * a + b * b - 1f) < 0.001f;
            }
            Check(equal, "fading from one loop to the next stays equally loud");
            int rate = SoundMath.Rate;
            // 1.25 cycles into a loop of 1200 rpm (0.1 s each) is a quarter cycle into one of 2400 rpm (0.05 s each).
            Check(Mathf.Abs(CarSoundRules.SamePlace((int)(0.125f * rate), 1200f, 2400f, rate) - 0.0125f * rate) <= 2f, "the next loop starts at the same point of the engine's turn");
        }

        private static void Volumes()
        {
            Check(CarSoundRules.EngineVolume(1f, 0.5f) > 1.8f * CarSoundRules.EngineVolume(0f, 0.5f) && CarSoundRules.EngineVolume(1f, 1f) <= 1f, "throttle makes an engine much louder, never over full");
            bool cut = false;
            bool open = false;
            for (float t = 0f; t < 1f; t += 0.01f)
            {
                cut |= CarSoundRules.Limiter(6480f, 6500f, 1f, t) < 1f;
                open |= CarSoundRules.Limiter(6480f, 6500f, 1f, t) == 1f;
            }
            Check(cut && open && CarSoundRules.Limiter(5000f, 6500f, 1f, 0.06f) == 1f, "the limiter stutters at the red line only");
            VehicleConfig config = VehicleConfigStore.Current;
            VehicleModelConfig hybrid = config.Model(config.ModelIndex("corvane_halden"));
            Check(CarSoundRules.OnBattery(hybrid, 5f, 1200f, true) && !CarSoundRules.OnBattery(hybrid, 25f, 2000f, true) && !CarSoundRules.OnBattery(hybrid, 5f, 1200f, false),
                "a hybrid hums in town, and uses its engine when fast or when the battery is empty");
            Check(CarSoundRules.SquealVolume(0.2f, 20f, RoadKind.Smooth) == 0f && CarSoundRules.SquealVolume(0.9f, 20f, RoadKind.Smooth) > 0.8f && CarSoundRules.SquealVolume(0.9f, 20f, RoadKind.Grass) == 0f,
                "tyres squeal when they slide, not on grass");
            Check(CarSoundRules.RoadVolume(20f, RoadKind.Rough) > CarSoundRules.RoadVolume(20f, RoadKind.Smooth) && CarSoundRules.RoadVolume(0f, RoadKind.Rough) == 0f, "cobbles are louder than asphalt, and a standing car is silent");
            Check(CarSoundRules.RoadOf("cobbles") == RoadKind.Rough && CarSoundRules.RoadOf("grass") == RoadKind.Grass && CarSoundRules.RoadOf("asphalt") == RoadKind.Smooth && CarSoundRules.RoadOf("bike_lane") == RoadKind.Smooth,
                "the road under the car chooses the noise");
            Check(CarSoundRules.WindVolume(30f, 0f) > 2f * CarSoundRules.WindVolume(30f, 1f) && CarSoundRules.WindVolume(30f, 1f) > 3f * CarSoundRules.WindVolume(15f, 1f), "wind grows with speed and roars through an open window");
            Check(CarSoundRules.CrashVolume(60) > CarSoundRules.CrashVolume(5) && CarSoundRules.IsHeavy(40) && !CarSoundRules.IsHeavy(5), "a harder crash is louder and has another sound");
            Check(CarSoundRules.Doppler(-30f) > 1.05f && CarSoundRules.Doppler(30f) < 0.95f && CarSoundRules.Doppler(0f) == 1f && CarSoundRules.Doppler(-900f) <= 1.35f, "a car that comes sounds higher than one that goes");
            Check(CarSoundRules.TickOutside(2f) < 0.2f && CarSoundRules.TickOutside(11f) == 0f, "indicators can hardly be heard outside");
        }

        private static void Caps()
        {
            Check(CarSoundRules.Full(GraphicsPreset.High) == 6 && CarSoundRules.Full(GraphicsPreset.Medium) == 4 && CarSoundRules.Full(GraphicsPreset.Low) == 3, "full sounds for the nearest 6, 4 or 3 cars on High, Medium and Low");
            float[] cars = { 30f, -1f, 12f, 69f, 90f, 45f, 8f };
            int[] picked = new int[16];
            int count = NearestPick.Pick(cars, cars.Length, CarSoundRules.MaxDistance, CarSoundRules.Full(GraphicsPreset.Low) + CarSoundRules.Simple(GraphicsPreset.Low), picked);
            Check(count == 6 && picked[0] == 1 && picked[1] == 6 && picked[2] == 2 && picked[3] == 0, "the own car first, then the nearest; too far is silent");
        }

        private static void Network()
        {
            VehicleState s = new VehicleState(Vector3.zero, 0f);
            VehicleSnapshot scraping = VehicleSnapshot.From(s, default, 0f, 0f, true);
            Check(scraping.Scraping && new VehicleOtherState(1d, scraping, 0).Snapshot.Scraping && !VehicleSnapshot.From(s, default, 0f, 0f).Scraping, "others hear a car scrape along a wall");
        }

        private static void Settings()
        {
            float before = VehicleClientSettings.RoadSound;
            VehicleClientSettings.RoadSound = 0.4f;
            VehicleClientSettings.ReloadSound();
            Check(Mathf.Abs(VehicleClientSettings.RoadSound - 0.4f) < 0.001f, "the volume is kept");
            VehicleClientSettings.RoadSound = 7f;
            Check(VehicleClientSettings.RoadSound == 1f, "and never over 100 %");
            VehicleClientSettings.RoadSound = before;
        }
    }
}
