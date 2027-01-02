using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    public static partial class SelfTestsRealism
    {
        private enum Trick
        {
            Power,
            PowerWithoutAids,
            Handbrake,
            Brake
        }

        private static float Slide(in VehicleState s)
        {
            return s.velocity.sqrMagnitude < 4f ? 0f : Mathf.DeltaAngle(s.yaw, Mathf.Atan2(s.velocity.x, s.velocity.y) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// Somebody with a keyboard gets the car sideways and then catches it, 0.15 seconds late like a person: fully left, fully right or nothing.
        /// Gives the largest slide in degrees; <paramref name="caught"/> is the seconds until it drives straight again, or less than 0.
        /// </summary>
        private static float Catch(string id, int level, float wet, Trick trick, out float caught)
        {
            VehicleSimulator sim = Sim(id, level, wet);
            float from = Mathf.Min(trick == Trick.Brake ? 80f : trick == Trick.Handbrake ? 55f : 45f, sim.Tuning.topSpeed * 3.06f) / 3.6f;
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, from));
            Queue<float> late = new Queue<float>();
            float most = 0f;
            float began = -1f;
            caught = -1f;
            for (float t = 0f; t < 9f; t += Dt)
            {
                float slide = Slide(s);
                float turning = s.yawRate * Mathf.Rad2Deg;
                float throttle = 0.3f;
                float brake = 0f;
                float steer = 0.7f;
                bool handbrake = false;
                if (began < 0f)
                {
                    bool now = t > 0.5f;
                    switch (trick)
                    {
                        case Trick.Handbrake:
                            handbrake = now;
                            steer = now ? 1f : 0.7f;
                            throttle = now ? 0f : 0.3f;
                            began = t > 1.1f ? t : -1f;
                            break;
                        case Trick.Brake:
                            brake = t > 1.5f ? 0.5f : 0f;
                            throttle = t > 1.5f ? 0f : 0.3f;
                            began = t > 2.5f ? t : -1f;
                            break;
                        default:
                            throttle = now ? 1f : 0.3f;
                            began = t > 3f || Mathf.Abs(slide) > 20f ? t : -1f;
                            break;
                    }
                }
                else
                {
                    late.Enqueue(slide - turning * 0.22f);
                    float seen = late.Count > 9 ? late.Dequeue() : 0f;
                    steer = Mathf.Abs(seen) > 3f ? Mathf.Sign(seen) : 0f;
                    throttle = 0.15f;
                    handbrake = false;
                    brake = 0f;
                    if (caught < 0f && Mathf.Abs(slide) < 4f && Mathf.Abs(turning) < 8f)
                    {
                        caught = t - began;
                    }
                }
                s = sim.Step(s, new VehicleCommand(0, Dt, throttle, brake, steer, handbrake, false, GearShift.None, GearMode.Automatic, 0f, trick == Trick.PowerWithoutAids));
                most = Mathf.Max(most, Mathf.Abs(Slide(s)));
                if (s.tumbling)
                {
                    caught = -1f;
                    return 180f;
                }
            }
            return most;
        }

        private static void Catching()
        {
            StringBuilder table = new StringBuilder("REALISM largest slide in degrees and seconds to catch it with keys, dry and wet: handbrake, braking in a corner, full throttle in a corner");
            for (int m = 0; m < config.models.Length; m++)
            {
                VehicleModelConfig model = config.models[m];
                if (model.IsTrailer || model.kind == "lifter")
                {
                    continue;
                }
                for (int level = 1; level <= 5; level += 2)
                {
                    table.Append('\n').Append(model.id.PadRight(17)).Append('L').Append(level);
                    for (float wet = 0f; wet <= 1f; wet += 1f)
                    {
                        foreach (Trick trick in new[] { Trick.Handbrake, Trick.Brake, Trick.Power })
                        {
                            float slide = Catch(model.id, level, wet, trick, out float seconds);
                            table.Append("   ").Append(F(slide)).Append(" / ").Append(F(seconds));
                            // A tractor is high and short: with its handbrake it turns around at level 5, and that is fine.
                            bool may = slide < (trick == Trick.Handbrake ? 90f : level == 5 ? 30f : 20f);
                            Check(may && (seconds >= 0f || model.kind == "tractor" || trick != Trick.Handbrake),
                                model.id + " level " + level + (wet > 0f ? " wet" : " dry") + " " + trick + ": slides " + F(slide) + " deg and is caught with keys in " + F(seconds) + " s");
                        }
                    }
                }
            }
            Debug.Log(table.ToString());
            float easy = Catch("velcore_fulmine", 1, 0f, Trick.PowerWithoutAids, out _);
            float real = Catch("velcore_fulmine", 5, 0f, Trick.PowerWithoutAids, out _);
            float helped = Catch("velcore_fulmine", 5, 0f, Trick.Power, out _);
            Check(easy < 15f && real > 20f && real < 90f && helped < 8f, "the supercar on full throttle in a corner: level 1 " + F(easy) + ", level 5 " + F(real) + ", level 5 with traction control " + F(helped) + " degrees sideways");
        }

        /// <summary>How much faster than the road the driven wheels turn when pulling away at full throttle, and the metres that were rubbed off.</summary>
        private static float Spin(string id, int level, float wet, bool aidsOff, out float rubbed, out bool helped)
        {
            VehicleSimulator sim = Sim(id, level, wet);
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f);
            float most = 0f;
            rubbed = 0f;
            helped = false;
            for (int i = 0; i < 120; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 1f, 0f, 0f, false, false, GearShift.None, GearMode.Automatic, 0f, aidsOff));
                most = Mathf.Max(most, Mathf.Max(s.spinFront, s.spinRear));
                rubbed += sim.WearFront + sim.WearRear;
                helped |= sim.TractionActive;
            }
            return most;
        }

        private static void Aids()
        {
            float with = Spin("velcore_fulmine", 5, 0f, false, out float rubbedWith, out bool acted);
            float without = Spin("velcore_fulmine", 5, 0f, true, out float rubbedWithout, out bool actedOff);
            Check(acted && !actedOff && without > with * 2f && rubbedWithout > rubbedWith + 2f, "supercar: traction control holds the wheels (" + F(with) + " m/s of spin), switched off they spin (" + F(without)
                + " m/s, " + F(rubbedWithout) + " m of rubber)");
            Spin("lindro_sedan", 5, 1f, true, out _, out bool sedan);
            Check(sedan, "a car without the switch keeps its traction control, whatever its driver sends");
            float old = Spin("zeppa_uno", 5, 1f, false, out _, out bool oldActed);
            float oldEasy = Spin("zeppa_uno", 2, 1f, false, out _, out bool easyActed);
            Check(!oldActed && easyActed && old > oldEasy, "the old small car has none at level 5 (" + F(old) + " m/s of spin in the wet), and gets it at the easy levels (" + F(oldEasy) + ")");
            foreach (string id in new[] { "zeppa_uno", "lindro_sedan", "velcore_fulmine", "astrel_kolos", "akkra_tractor" })
            {
                VehicleModelConfig model = config.Model(config.ModelIndex(id));
                float locked = Brakes(id, false, out bool worked);
                Check(worked == model.abs && (model.abs ? locked < 0.2f : locked > 0.5f), id + (model.abs ? " has ABS: it works and the wheels keep turning" : " has no ABS: the wheels lock") + " at level 5 (" + F(locked) + " s locked)");
            }
            VehicleCommand sent = new VehicleCommand(1, Dt, 1f, 0f, 0f, true, true, GearShift.None, GearMode.Manual, 0.5f, true);
            Check(sent.IsValid && sent.AidsOff && sent.Mode == GearMode.Manual && sent.Handbrake && sent.Direct && !new VehicleCommand(1, Dt, 1f, 0f, 0f, true, true, GearShift.None, GearMode.Manual, 0.5f).AidsOff,
                "the command of a driver says whether the aids are off, next to everything else");
            Check(Screens.CarWarnings.Aids(true, false, false, true) == Screens.CarWarning.Abs && Screens.CarWarnings.Aids(false, true, false, true) == Screens.CarWarning.Traction
                && Screens.CarWarnings.Aids(true, true, false, false) == Screens.CarWarning.None && Screens.CarWarnings.Aids(false, false, true, false) == (Screens.CarWarning.Abs | Screens.CarWarning.Traction),
                "the lamps of the aids blink while they work and stay on while they are off");
            Check(Brakes("velcore_fulmine", true, out bool off) > 0.5f && !off, "supercar: with the aids off the brakes lock the wheels");
        }

        private static float Brakes(string id, bool aidsOff, out bool worked)
        {
            VehicleSimulator sim = Sim(id, 5);
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, Mathf.Min(22f, sim.Tuning.topSpeed * 0.95f)));
            float locked = 0f;
            worked = false;
            for (int i = 0; i < 400 && s.velocity.magnitude > 2f; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 1f, 0f, false, false, GearShift.None, GearMode.Automatic, 0f, aidsOff));
                worked |= sim.AbsActive;
                locked += s.spinFront < -s.ForwardSpeed * 0.7f ? Dt : 0f;
            }
            return locked;
        }

        // ---------------------------------------------------------------- a slow connection

        /// <summary>
        /// Driving with 150 ms there and back, one of ten messages lost and a road that the server already finds a little wetter: what the driver
        /// sees at once must be what the server decides, so the car is hardly ever moved.
        /// </summary>
        private static void Connection()
        {
            foreach (string id in new[] { "lindro_sedan", "velcore_fulmine", "astrel_kolos" })
            {
                foreach (int level in new[] { 3, 5 })
                {
                    float same = Driven(id, level, 0f, out int none, out _);
                    Check(none == 0 && same == 0f, id + " level " + level + ": with 150 ms of delay and lost messages the server agrees with the driver (" + none + " corrections)");
                    float largest = Driven(id, level, 0.03f, out int some, out float apart);
                    Check(largest < 0.6f && apart < 1.5f, id + " level " + level + ": with a road that is a little wetter for the server " + some + " small corrections, the largest " + F(largest * 100f) + " cm");
                }
            }
        }

        private static float Driven(string id, int level, float wetter, out int corrections, out float apart)
        {
            const int Way = 5;
            VehicleSimulator here = Sim(id, level, 0.5f);
            VehicleSimulator there = Sim(id, level, 0.5f + wetter);
            VehicleState start = VehicleState.InDrive(Vector3.zero, 0f);
            VehiclePredictor driver = new VehiclePredictor(here, start, 0);
            VehicleAuthority server = new VehicleAuthority(there, start);
            Queue<(int at, uint last)> up = new Queue<(int, uint)>();
            Queue<(int at, uint handled, VehicleState state)> down = new Queue<(int, uint, VehicleState)>();
            System.Random lost = new System.Random(5);
            apart = 0f;
            bool clutch = level == 5;
            for (int i = 0; i < 1500; i++)
            {
                float t = i * Dt;
                DrivingInput input = new DrivingInput
                {
                    throttle = t % 7f < 4.5f ? 1f : 0f, brake = t % 7f > 5.5f ? 1f : 0f, steer = Mathf.Sin(t * 0.9f) > 0.3f ? 1f : Mathf.Sin(t * 0.9f) < -0.3f ? -1f : 0f, handbrake = t % 11f > 10.4f,
                    mode = clutch ? GearMode.Sequential : GearMode.Automatic, shift = clutch && i % 90 == 60 && t % 7f < 4.5f ? GearShift.Up : clutch && i % 420 == 400 ? GearShift.Gear1 : GearShift.None
                };
                driver.Advance(Dt, input);
                if (i % 2 == 0 && lost.NextDouble() > 0.1)
                {
                    up.Enqueue((i + Way, driver.Newest));
                }
                while (up.Count > 0 && up.Peek().at <= i)
                {
                    uint last = up.Dequeue().last;
                    for (uint n = server.Handled + 1; n <= last; n++)
                    {
                        server.Handle(driver.Get(n));
                    }
                }
                server.Elapse(Dt, true);
                if (i % 2 == 0 && lost.NextDouble() > 0.1)
                {
                    down.Enqueue((i + Way, server.Handled, server.State));
                }
                while (down.Count > 0 && down.Peek().at <= i)
                {
                    (int _, uint handled, VehicleState state) = down.Dequeue();
                    apart = Mathf.Max(apart, driver.Answer(handled, state, false).magnitude);
                }
            }
            corrections = driver.Corrections;
            return driver.LargestCorrection;
        }
    }
}
