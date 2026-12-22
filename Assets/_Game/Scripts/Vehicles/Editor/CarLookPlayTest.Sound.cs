using System.Collections;
using CityGame.Settings;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>The sounds of the same nine cars: how many are heard on every quality, what a drive sounds like in numbers, and what it costs.</summary>
    public static partial class CarLookPlayTest
    {
        private const int CostFrames = 240;

        private static IEnumerator Sounds()
        {
            Check(CarSoundBank.Ready && CarSoundBank.ReadyAfter < 2f,
                "sound: ready " + CarSoundBank.ReadyAfter.ToString("0.00") + " s after the first car (" + Mathf.RoundToInt(CarSoundBank.WorkMilliseconds) + " ms of work on other cores)");
            foreach (VehicleEntry entry in Row)
            {
                Cabin(entry, true, 0);
            }
            yield return SoundCaps();
            yield return DriveSounds();
            yield return HybridSounds();
            yield return CarEvents();
            BackInRow();
            foreach (VehicleEntry entry in Row)
            {
                Cabin(entry, false, 0);
            }
            yield return 0.5f;
        }

        private static VehicleEntry Of(string model)
        {
            return Row[Config.ModelIndex(model)];
        }

        private static void Cabin(VehicleEntry entry, bool engine, byte windows)
        {
            VehicleCabin cabin = entry.net.Cabin;
            cabin.EngineOn = engine;
            cabin.windows = windows;
            entry.net.ServerSetCabin(cabin);
        }

        private static IEnumerator SoundCaps()
        {
            // Electric cars and hybrids are silent while they stand: with the horns every car has something to play.
            foreach (VehicleEntry entry in Row)
            {
                entry.net.ServerSetLamps(VehicleLamps.Horn);
            }
            foreach (GraphicsPreset preset in new[] { GraphicsPreset.High, GraphicsPreset.Medium, GraphicsPreset.Low })
            {
                Use(preset);
                yield return 0.7f;
                int full = 0;
                int simple = 0;
                int sources = 0;
                foreach (VehicleEntry entry in Row)
                {
                    full += entry.net.Sound.Level == CarSoundLevel.Full ? 1 : 0;
                    simple += entry.net.Sound.Level == CarSoundLevel.Simple ? 1 : 0;
                    foreach (AudioSource source in entry.net.GetComponentsInChildren<AudioSource>())
                    {
                        sources += source.isPlaying ? 1 : 0;
                    }
                }
                int most = CarSoundRules.Full(preset);
                Check(full == most && full == VehicleAudio.AudibleCount && simple == Mathf.Min(Row.Count - most, CarSoundRules.Simple(preset)) && sources <= 32,
                    "sound on " + preset + ": " + full + " cars in full, " + simple + " simple, " + (Row.Count - full - simple) + " silent (" + sources + " sources)");
                yield return Cost(preset);
            }
            foreach (VehicleEntry entry in Row)
            {
                entry.net.ServerSetLamps(0);
            }
        }

        /// <summary>Main thread time of all car sounds with nine running engines, what the audio thread says, and the garbage.</summary>
        private static IEnumerator Cost(GraphicsPreset preset)
        {
            float sum = 0f;
            float worst = 0f;
            float dsp = 0f;
            for (int i = 0; i < CostFrames; i++)
            {
                yield return null;
                sum += CarSoundMixer.FrameMilliseconds;
                worst = Mathf.Max(worst, CarSoundMixer.FrameMilliseconds);
                dsp += UnityStats.audioDSPLoad;
            }
            float average = sum / CostFrames;
            Recorder garbage = Recorder.Get("GC.Alloc");
            garbage.FilterToCurrentThread();
            garbage.enabled = false;
            garbage.enabled = true;
            for (int i = 0; i < 100; i++)
            {
                CarSoundMixer.TickAll();
            }
            garbage.enabled = false;
            int made = garbage.sampleBlockCount;
            garbage.CollectFromAllThreads();
            Check(average < 0.3f, "sound cost on " + preset + ": " + average.ToString("0.000") + " ms per frame on the main thread (worst " + worst.ToString("0.00") + "), audio thread load "
                + (dsp / CostFrames * 100f).ToString("0.00") + " %");
            Check(made == 0, "sound: no garbage in 100 frames (" + made + " times)");
        }

        /// <summary>To the start of the long straight, with the player next to the car so it is heard.</summary>
        private static IEnumerator ToTheTrack(VehicleNet net)
        {
            Vector3 start = L.World(new Vector3(-L.TrackStraightHalf, 0.1f, -L.TrackRadius));
            net.ServerPlace(start, 90f);
            Player.ServerTeleport(start + Vector3.back * 3f, 0f);
            yield return 1f;
        }

        private static IEnumerator DriveSounds()
        {
            Use(GraphicsPreset.High);
            VehicleEntry fast = Of("velcore_fulmine");
            VehicleNet net = fast.net;
            VehicleAudio sound = net.Sound;
            yield return ToTheTrack(net);
            int doors = sound.Played(CarSound.DoorOpen);
            Seat(fast, true);
            yield return 1.5f;
            Check(sound.Played(CarSound.DoorOpen) > doors && sound.LastShot != CarSound.Count && sound.Played(CarSound.DoorShutSolid) > 0, "sound: the door opens and falls shut");
            int stops = sound.Played(CarSound.StopBig);
            Cabin(fast, false, 0);
            yield return 0.5f;
            Check(sound.HeardRpm == 0f && sound.Played(CarSound.StopBig) == stops + 1, "sound: the engine shuts off and is silent");
            int starts = sound.Played(CarSound.StartBig);
            Cabin(fast, true, 0);
            yield return 1.2f;
            Check(sound.HeardRpm > 500f && sound.Played(CarSound.StartBig) == starts + 1 && sound.Muffled, "sound: it starts, then idles (" + sound.HeardRpm.ToString("0") + " rpm), dull with the windows shut");
            float idle = sound.EngineVolume;
            VehicleNet.TestAutoDrive = true;
            VehicleNet.TestThrottle = 1f;
            float follows = 0f;
            float loudest = 0f;
            float lowest = float.MaxValue;
            float highest = 0f;
            for (int i = 0; i < 45; i++)
            {
                yield return 0.1f;
                follows += Mathf.Abs(sound.HeardRpm / Mathf.Max(net.Shown.rpm, 680f) - 1f) < 0.15f ? 1f : 0f;
                loudest = Mathf.Max(loudest, sound.EngineVolume);
                if (i > 10)
                {
                    lowest = Mathf.Min(lowest, sound.HeardRpm);
                    highest = Mathf.Max(highest, sound.HeardRpm);
                }
            }
            Check(follows >= 38f && highest > lowest * 1.3f && loudest > idle * 1.5f,
                "sound: the engine follows its speed (" + follows + " of 45 times, " + lowest.ToString("0") + " to " + highest.ToString("0") + " rpm) and gets louder under load");
            float shutWind = sound.WindVolume;
            float shutRoad = sound.RoadVolume;
            float at = net.Shown.speed * 3.6f;
            Check(shutWind > 0f && shutRoad > 0f, "sound: wind and road at " + at.ToString("0") + " km/h");
            Cabin(fast, true, 3);
            yield return 1f;
            Check(!sound.Muffled && sound.WindVolume > shutWind * 1.5f, "sound: open windows let in the wind and the whole engine (" + shutWind.ToString("0.00") + " to " + sound.WindVolume.ToString("0.00") + ")");
            int crackles = sound.Played(CarSound.CrackleA) + sound.Played(CarSound.CrackleB) + sound.Played(CarSound.CrackleC);
            VehicleNet.TestThrottle = 0f;
            yield return 0.6f;
            Check(sound.Played(CarSound.CrackleA) + sound.Played(CarSound.CrackleB) + sound.Played(CarSound.CrackleC) > crackles, "sound: the supercar crackles when the throttle closes");
            int clicks = sound.Played(CarSound.HandbrakeOn);
            VehicleNet.TestHandbrake = true;
            VehicleNet.TestSteer = 1f;
            float squeal = 0f;
            for (int i = 0; i < 15; i++)
            {
                yield return 0.1f;
                squeal = Mathf.Max(squeal, sound.SquealVolume);
            }
            Check(squeal > 0.1f && sound.Played(CarSound.HandbrakeOn) > clicks, "sound: the handbrake clicks and the sliding tyres squeal (" + squeal.ToString("0.00") + ")");
            VehicleNet.TestSteer = 0f;
            VehicleNet.TestBrake = 1f;
            yield return 2f;
            StopDriving();
            Seat(fast, false);
            yield return 0.3f;
        }

        private static IEnumerator HybridSounds()
        {
            VehicleEntry estate = Of(Estate);
            VehicleAudio sound = estate.net.Sound;
            yield return ToTheTrack(estate.net);
            Seat(estate, true);
            yield return 0.6f;
            Cabin(estate, true, 0);
            yield return 1.2f;
            Check(sound.HeardRpm == 0f, "sound: a hybrid with charge stands still without an engine");
            VehicleNet.TestAutoDrive = true;
            VehicleNet.TestThrottle = 0.35f;
            bool humming = false;
            for (int i = 0; i < 25; i++)
            {
                yield return 0.1f;
                humming |= sound.MotorVolume > 0.01f && sound.HeardRpm == 0f;
            }
            VehicleNet.TestThrottle = 1f;
            for (int i = 0; i < 80 && estate.net.Shown.speed < 60f / 3.6f; i++)
            {
                yield return 0.1f;
            }
            yield return 1f;
            Check(humming && sound.HeardRpm > 700f && sound.EngineVolume > sound.MotorVolume, "sound: it hums in town and its engine takes over when fast (" + (estate.net.Shown.speed * 3.6f).ToString("0") + " km/h)");
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestBrake = 1f;
            yield return 3f;
            StopDriving();
            Seat(estate, false);
            yield return 0.3f;
        }

        private static IEnumerator CarEvents()
        {
            BackInRow();
            yield return 0.6f;
            VehicleEntry middle = Row[4];
            VehicleAudio sound = middle.net.Sound;
            for (int i = 0; i < 30 && sound.Level != CarSoundLevel.Full; i++)
            {
                yield return 0.1f;
            }
            yield return 0.2f;
            int light = sound.Played(CarSound.CrashLight) + sound.Played(CarSound.CrashHeavy) + sound.Played(CarSound.CrashHeavyB);
            Service.ServerFrame(middle.net, 14f, new Vector2(0f, 1f), 0, 0f, 0f, 0f, 0.02f);
            yield return 0.3f;
            Check(sound.Played(CarSound.CrashLight) + sound.Played(CarSound.CrashHeavy) + sound.Played(CarSound.CrashHeavyB) > light, "sound: a crash crunches");
            int parts = sound.Played(CarSound.PartOff);
            middle.net.ServerSetMissingParts((ushort)(middle.net.MissingParts | 1 << VehicleLooseParts.DoorFrontLeft));
            yield return 0.3f;
            Check(sound.Played(CarSound.PartOff) == parts + 1, "sound: a door that comes off clatters");
            string horns = string.Empty;
            foreach (VehicleEntry entry in new[] { Of("zeppa_uno"), Of("corvane_eq"), Of("lindro_sedan") })
            {
                entry.net.ServerSetLamps(VehicleLamps.Horn);
                yield return 0.3f;
                horns += (entry.net.Sound.HornLoop.Clip != null ? entry.net.Sound.HornLoop.Clip.name : "none") + ", ";
                entry.net.ServerSetLamps(0);
                yield return 0.2f;
            }
            Check(horns == "Car HornCheap, Car HornTop, Car HornMid, ", "sound: every tier has its own horn (" + horns + ")");
            VehicleNet police = Of("politie").net;
            police.ServerPlace(L.World(new Vector3(0f, 0.1f, 120f)), 90f);
            police.ServerSetLamps(VehicleLamps.Siren);
            yield return 0.8f;
            float distance = Vector3.Distance(police.transform.position, Camera.main.transform.position);
            float loud = police.Sound.SirenLoop.Volume;
            Check(police.Sound.Level == CarSoundLevel.Silent && loud > 0.5f && police.Sound.SirenLoop.Clip.name == "Car TwoTone", "sound: the siren is heard " + distance.ToString("0") + " m away, where the car itself is silent");
            police.ServerSetLamps(VehicleLamps.SirenWail);
            yield return 0.5f;
            Check(police.Sound.SirenLoop.Clip != null && police.Sound.SirenLoop.Clip.name == "Car Wail", "sound: the other siren key changes it to the howl");
            police.ServerSetLamps(0);
            yield return 0.5f;
            Check(!police.Sound.SirenLoop.Playing, "sound: and off is silent");
            float before = CityGame.Audio.GameAudio.Get(CityGame.Audio.SoundGroup.OtherEngines);
            float beforeOwn = CityGame.Audio.GameAudio.Get(CityGame.Audio.SoundGroup.OwnEngine);
            CityGame.Audio.GameAudio.Set(CityGame.Audio.SoundGroup.OtherEngines, 0f);
            CityGame.Audio.GameAudio.Set(CityGame.Audio.SoundGroup.OwnEngine, 0f);
            yield return 0.2f;
            VehicleAudio petrol = Of("lindro_sedan").net.Sound;
            Check(petrol.EngineVolume == 0f, "sound: the slider switches the engines off");
            CityGame.Audio.GameAudio.Set(CityGame.Audio.SoundGroup.OtherEngines, before);
            CityGame.Audio.GameAudio.Set(CityGame.Audio.SoundGroup.OwnEngine, beforeOwn);
            yield return 0.2f;
            Check(before <= 0f || petrol.EngineVolume > 0f, "sound: and on again");
        }
    }
}
