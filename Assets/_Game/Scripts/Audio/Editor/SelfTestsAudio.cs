using CityGame.Core.EditorTools;
using CityGame.UI;
using CityGame.Vehicles;
using CityGame.Vehicles.Screens;
using CityGame.Voice;
using UnityEngine;

namespace CityGame.Audio.EditorTools
{
    /// <summary>The Sound tab without Play mode: sliders and gains, engine ducking, the voice limiter, and the power of car screens and radios.</summary>
    public static class SelfTestsAudio
    {
        public static void Run()
        {
            Sliders();
            Ducking();
            Limiter();
            Power();
            Accessory();
            Outside();
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "audio: " + what);
        }

        private static void Sliders()
        {
            float[] before = new float[GameAudio.Count];
            for (int i = 0; i < before.Length; i++)
            {
                before[i] = GameAudio.Get((SoundGroup)i);
            }
            bool duck = GameAudio.DuckEngines;
            Check(GameAudio.Names.Length == GameAudio.Count && (int)SoundGroup.Phone == GameAudio.Count - 1, "every group has a name");
            Check(GameAudio.Most(SoundGroup.Voice) == 4f && GameAudio.Most(SoundGroup.Master) == 1f, "voices go to 400 %, the rest to 100 %");
            bool ok = true;
            for (int i = 0; i < GameAudio.Count; i++)
            {
                SoundGroup g = (SoundGroup)i;
                ok &= GameAudio.GainOf(g, 0f) == 0f && GameAudio.GainOf(g, 1f) == 1f && GameAudio.GainOf(g, -3f) == 0f && GameAudio.GainOf(g, float.NaN) == 0f;
                ok &= GameAudio.GainOf(g, 99f) == (g == SoundGroup.Voice ? 4f : 1f);
            }
            Check(ok, "0 % is silent, 100 % is unchanged and nothing goes past the end");
            Check(GameAudio.GainOf(SoundGroup.OwnEngine, 0.2f) < 0.05f, "an engine at 20 % is at least 26 dB down, far below a voice");
            Check(Mathf.Approximately(GameAudio.GainOf(SoundGroup.Voice, 2.5f), 2.5f), "a voice at 250 % is two and a half times as loud");
            int heard = 0;
            System.Action count = () => heard++;
            GameAudio.Changed += count;
            GameAudio.Set(SoundGroup.OwnEngine, 0.3f);
            GameAudio.Set(SoundGroup.OwnEngine, 0.3f);
            GameAudio.Set(SoundGroup.OtherEngines, 0.6f);
            GameAudio.Changed -= count;
            Check(heard == 2, "a moved slider is told once");
            Check(Mathf.Approximately(VehicleClientSettings.EngineGain(true), 0.09f * EngineDucking.Current) && Mathf.Approximately(VehicleClientSettings.EngineGain(false), 0.36f * EngineDucking.Current),
                "the own engine and other engines have their own slider");
            GameAudio.Set(SoundGroup.Voice, 3.7f);
            GameAudio.Reload();
            Check(Mathf.Approximately(GameAudio.Get(SoundGroup.OwnEngine), 0.3f) && Mathf.Approximately(GameAudio.Get(SoundGroup.Voice), 3.7f), "the places are kept");
            Check(Mathf.Approximately(VoiceSettings.OutputVolume, 3.7f), "the voice page and the Sound tab share one slider");
            Check(SettingsWindow.Snap(1.04f, 4f) == 1f && Mathf.Approximately(SettingsWindow.Snap(0.504f, 1f), 0.5f) && Mathf.Approximately(SettingsWindow.Snap(3.996f, 4f), 4f), "sliders rest on whole percents and 100 % is easy to hit");
            for (int i = 0; i < before.Length; i++)
            {
                GameAudio.Set((SoundGroup)i, before[i]);
            }
            GameAudio.DuckEngines = duck;
        }

        private static void Ducking()
        {
            EngineDucking d = new EngineDucking();
            for (int i = 0; i < 100; i++)
            {
                d.Step(false, true, 0.02f);
            }
            Check(d.Value == 1f, "with the switch off engines never go down");
            float last = 1f;
            float biggest = 0f;
            for (int i = 0; i < 15; i++)
            {
                float v = d.Step(true, true, 0.02f);
                biggest = Mathf.Max(biggest, last - v);
                last = v;
            }
            Check(Mathf.Approximately(d.Value, EngineDucking.Low), "engines are down within 0.3 seconds of the first word");
            Check(biggest < 0.12f, "without a jump");
            for (int i = 0; i < 20; i++)
            {
                d.Step(true, false, 0.02f);
            }
            Check(Mathf.Approximately(d.Value, EngineDucking.Low), "a pause between words does not bring them back");
            for (int i = 0; i < 90; i++)
            {
                d.Step(true, false, 0.02f);
            }
            Check(d.Value == 1f, "after the talking they come back");
        }

        private static void Limiter()
        {
            const int rate = 48000;
            float release = VoiceLimiter.ReleasePerSample(rate);
            float[] gains = { 1.5f, 4f, 4f };
            float[] sizes = { 0.2f, 0.12f, 0.7f };
            for (int g = 0; g < gains.Length; g++)
            {
                VoiceLimiter limiter = default;
                double sin = 0, cos = 0, all = 0;
                float top = 0f;
                int from = rate / 2;
                for (int i = 0; i < rate; i++)
                {
                    float phase = 2f * Mathf.PI * 220f * i / rate;
                    float v = limiter.Next(sizes[g] * Mathf.Sin(phase), gains[g], release, 1f / rate);
                    top = Mathf.Max(top, Mathf.Abs(v));
                    if (i >= from)
                    {
                        sin += v * Mathf.Sin(phase);
                        cos += v * Mathf.Cos(phase);
                        all += v * v;
                    }
                }
                int n = rate - from;
                double fundamental = (sin * sin + cos * cos) * 2d / ((double)n * n);
                double dirt = System.Math.Sqrt(System.Math.Max(0d, all / n - fundamental) / (all / n));
                Check(top <= 1f, "limiter: never over full scale (" + gains[g] + " times " + sizes[g] + ": " + top + ")");
                Check(dirt < 0.05d, "limiter: a boosted tone stays a tone (" + gains[g] + " times " + sizes[g] + ", " + (dirt * 100d).ToString("0.0") + " % distortion)");
            }
            VoiceLimiter quiet = default;
            float whisper = 0f;
            for (int i = 0; i < 4800; i++)
            {
                whisper = Mathf.Max(whisper, Mathf.Abs(quiet.Next(0.05f * Mathf.Sin(i * 0.05f), 4f, release, 1f / rate)));
            }
            Check(Mathf.Abs(whisper - 0.2f) < 0.005f, "limiter: a quiet voice at 400 % really is four times as loud");
        }

        private static void Power()
        {
            CarPower p = default;
            Check(!p.Step(false, false, 0.1f, 8f), "power: a car that was never started is dark");
            Check(p.Step(true, false, 0.1f, 8f), "power: the engine gives it");
            bool all = true;
            for (int i = 0; i < 79; i++)
            {
                all &= p.Step(false, false, 0.1f, 8f);
            }
            Check(all, "power: after the engine stalls it stays for the grace time");
            Check(p.Step(true, false, 0.1f, 8f), "power: started again in time nothing went off");
            for (int i = 0; i < 79; i++)
            {
                all &= p.Step(false, false, 0.1f, 8f);
            }
            Check(all, "power: and the grace time is whole again");
            p.Step(false, false, 0.2f, 8f);
            Check(!p.Step(false, false, 0.1f, 8f), "power: then it goes off");
            p.Wake(8f);
            Check(p.Step(false, false, 0.1f, 8f), "power: a touch wakes the screen");
            for (int i = 0; i < 1000; i++)
            {
                all &= p.Step(false, true, 1f, 8f);
            }
            Check(all && p.Step(false, false, 1f, 8f), "power: accessory mode keeps it on, and has the same grace time after it");
            Check(!default(CarPower).Step(false, false, 0.1f, 0f), "power: a grace time of 0 is allowed");
            Check(VehicleConfigStore.Current.cabin.screens_stay_on_seconds >= 0f && new CabinConfig().screens_stay_on_seconds == 8f, "power: 8 seconds unless the config says something else");
        }

        private static void Accessory()
        {
            CabinFacts car = new CabinFacts { hasKey = false, hasEnergy = true, engineWorks = true, onWheels = true, windows = 4 };
            VehicleCabin cabin = default;
            Check(CabinRules.Apply(ref cabin, CabinAction.Accessory, 2, 0, car) == null && cabin.Accessory && !cabin.EngineOn, "accessory: on without the engine");
            CabinRules.LeftSeat(ref cabin, 0, false);
            Check(cabin.Accessory, "accessory: stays while somebody sits in front");
            CabinRules.LeftSeat(ref cabin, 1, true);
            Check(!cabin.Accessory, "accessory: ends when the last person in front gets out");
            Check(CabinRules.Apply(ref cabin, CabinAction.Accessory, 1, 2, car) != null && !cabin.Accessory, "accessory: not from the back seat");
            car.hasEnergy = false;
            Check(CabinRules.Apply(ref cabin, CabinAction.Accessory, 1, 0, car) != null && !cabin.Accessory, "accessory: not with an empty car");
            VehicleCabin a = default;
            VehicleCabin b = default;
            a.Powered = true;
            Check(!a.Equals(b), "power is synced to everybody");
        }

        private static void Outside()
        {
            Check(CarRadioOutside.Gain(1f, true) > CarRadioOutside.Gain(1f, false) && CarRadioOutside.Gain(1f, false) > 0.2f, "radio from outside: louder through an open window, still heard through a shut one");
            Check(CarRadioOutside.Gain(12f, true) < CarRadioOutside.Gain(4f, true) && CarRadioOutside.Gain(CarRadioOutside.Silent, true) == 0f, "radio from outside: softer with the distance");
        }
    }
}
