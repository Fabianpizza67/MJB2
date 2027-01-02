using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Shifting down by hand to a gear that is far too low for the speed: it always goes in, the engine is turned past its limit, and it holds
    /// the car back; hard with a quick clutch, soft with a slow one. With every vehicle that has gears, and with a slow connection too.
    /// </summary>
    public static class SelfTestsDownshift
    {
        private const float Dt = 1f / 60f;
        private const float Quick = 0.1f;
        private const float Slow = 2f;
        /// <summary>A clutch that works by itself: paddles, keys and buttons.</summary>
        private const float ByItself = 0f;

        private static VehicleConfig config;

        /// <summary>What one downshift did.</summary>
        private struct Result
        {
            public bool refused;
            public bool stalled;
            public bool rolled;
            /// <summary>The car went faster with no foot on the throttle.</summary>
            public bool pushed;
            /// <summary>The hardest braking, in g over a tenth of a second.</summary>
            public float hardest;
            /// <summary>The highest engine speed, in redlines.</summary>
            public float revs;
            public float lockedSeconds;
            public float slide;
            public bool aids;
            public float wear;
            public float impact;
            public float kmh;
        }

        public static void Run()
        {
            config = VehicleConfigStore.Current;
            GoesIn();
            HowHard();
            Skids();
            Protected();
            Heard();
            Connection();
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "downshift: " + what);
        }

        private static string F(float value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static VehicleSimulator Sim(string model, int level, float wet = 0f)
        {
            return new VehicleSimulator(VehicleConfigStore.Tuning(config.ModelIndex(model), level), new FlatVehicleWorld()) { Wetness = wet };
        }

        private static GearShift To(int gear)
        {
            return (GearShift)((int)GearShift.Gear1 + gear - 1);
        }

        /// <summary>The speed at which this gear has the engine at its limit, in m/s.</summary>
        private static float Limit(VehicleTuning t, int gear)
        {
            return t.redlineRpm / t.Rpm(1f, gear);
        }

        private static Result Down(string id, int level, int gear, float metresPerSecond, float release, float wet = 0f, float steer = 0f, bool aidsOff = false, float seconds = 3f)
        {
            VehicleSimulator sim = Sim(id, level, wet);
            VehicleTuning t = sim.Tuning;
            GearMode mode = release <= ByItself ? GearMode.Sequential : GearMode.Manual;
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, metresPerSecond));
            s.gear = (sbyte)t.gears;
            s.byHand = true;
            s.rpm = t.Rpm(metresPerSecond, t.gears);
            float pedal = mode == GearMode.Manual ? 1f : 0f;
            s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, steer, false, false, To(gear), mode, pedal, aidsOff));
            Result r = new Result { refused = s.gear != gear || sim.LastShift != GearAnswer.Fine };
            float before = s.ForwardSpeed;
            float last = before;
            for (int i = 1; i < seconds / Dt; i++)
            {
                pedal = mode == GearMode.Manual ? Mathf.MoveTowards(pedal, 0f, Dt / release) : 0f;
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, steer, false, false, GearShift.None, mode, pedal, aidsOff));
                float now = s.ForwardSpeed;
                if (i % 6 == 0)
                {
                    r.hardest = Mathf.Max(r.hardest, (before - now) / (6f * Dt) / VehicleTuning.Gravity);
                    before = now;
                }
                float spin = t.frontDrive > 0.5f ? s.spinFront : s.spinRear;
                r.lockedSeconds += spin < -0.3f * Mathf.Max(1f, now) ? Dt : 0f;
                r.pushed |= now > last + 0.01f && t.Rpm(now, gear) > t.idleRpm * 1.5f;
                last = now;
                r.stalled |= s.stalled;
                r.rolled |= s.tumbling;
                r.revs = Mathf.Max(r.revs, s.rpm / t.redlineRpm);
                r.slide = now > 3f ? Mathf.Max(r.slide, Mathf.Abs(Mathf.DeltaAngle(s.yaw, Mathf.Atan2(s.velocity.x, s.velocity.y) * Mathf.Rad2Deg))) : r.slide;
                r.aids |= sim.AbsActive || sim.TractionActive;
                r.wear += sim.WearFront + sim.WearRear;
                r.impact = Mathf.Max(r.impact, sim.LastImpact);
            }
            r.kmh = s.ForwardSpeed * 3.6f;
            return r;
        }

        /// <summary>Every vehicle with gears, every way of shifting by hand, every gear, from just too fast to the top speed.</summary>
        private static void GoesIn()
        {
            int tried = 0;
            foreach (VehicleModelConfig model in config.models)
            {
                VehicleTuning t = Sim(model.id, 3).Tuning;
                if (t.electric || t.gears < 2)
                {
                    continue;
                }
                string wrong = string.Empty;
                foreach (int level in new[] { 1, 3, 5 })
                {
                    for (int gear = 1; gear < t.gears; gear++)
                    {
                        foreach (float release in new[] { ByItself, Quick, Slow })
                        {
                            foreach (float fast in new[] { 1.07f, 1.6f, 10f })
                            {
                                Result r = Down(model.id, level, gear, Mathf.Min(Limit(t, gear) * fast, t.topSpeed * 0.98f), release, level == 3 ? 1f : 0f, 0f, false, 1.5f);
                                tried++;
                                if (r.refused || r.rolled || r.pushed || r.impact > 0f || r.stalled && release <= ByItself)
                                {
                                    wrong += " level " + level + " gear " + gear + " x" + F(fast) + " in " + F(release) + (r.refused ? " refused" : string.Empty) + (r.rolled ? " rolled" : string.Empty)
                                        + (r.pushed ? " pushed" : string.Empty) + (r.impact > 0f ? " hit" : string.Empty) + (r.stalled ? " stalled" : string.Empty) + ";";
                                }
                            }
                        }
                    }
                }
                Check(wrong.Length == 0, model.id + ": every lower gear goes in by hand at every speed, and never pushes or harms the car" + wrong);
            }
            Check(tried > 500, tried + " downshifts tried");
        }

        private static void HowHard()
        {
            StringBuilder table = new StringBuilder("Downshift far too early, level 5, dry (g at the hardest, engine speed in redlines, km/h after 3 s)\n");
            foreach (string id in new[] { "zeppa_uno", "lindro_sedan", "velcore_fulmine", "politie", "lindro_vrachter", "astrel_kolos", "astrel_titan" })
            {
                VehicleTuning t = Sim(id, 5).Tuning;
                float fast = Limit(t, 2) * 1.5f;
                Result quick = Down(id, 5, 2, fast, Quick);
                Result slow = Down(id, 5, 2, fast, Slow);
                Result paddles = Down(id, 5, 2, fast, ByItself);
                table.Append(id.PadRight(17)).Append((fast * 3.6f).ToString("0")).Append(" km/h to 2: quick ").Append(F(quick.hardest)).Append(" / ").Append(F(quick.revs)).Append(" / ").Append(quick.kmh.ToString("0"))
                    .Append("   slow ").Append(F(slow.hardest)).Append(" / ").Append(F(slow.revs)).Append(" / ").Append(slow.kmh.ToString("0"))
                    .Append("   paddles ").Append(F(paddles.hardest)).Append(" / ").Append(F(paddles.revs)).Append(" / ").Append(paddles.kmh.ToString("0")).Append('\n');
                Check(quick.revs > 1.1f && paddles.revs > 1.1f, id + ": the wheels turn the engine past its limit");
                Check(quick.hardest > 0.25f && paddles.hardest > 0.25f, id + ": that brakes hard (" + F(quick.hardest) + " g, paddles " + F(paddles.hardest) + ")");
                Check(slow.hardest <= quick.hardest + 0.06f, id + ": a slow clutch is not harder (" + F(slow.hardest) + " g)");
                // What counts is the first moment: the slow foot spreads it.
                float quickStart = fast * 3.6f - Down(id, 5, 2, fast, Quick, 0f, 0f, false, 0.6f).kmh;
                float slowStart = fast * 3.6f - Down(id, 5, 2, fast, Slow, 0f, 0f, false, 0.6f).kmh;
                Check(slowStart < quickStart * 0.6f, id + ": and begins much softer (" + slowStart.ToString("0.0") + " against " + quickStart.ToString("0.0") + " km/h in the first 0.6 s)");
            }
            Debug.Log(table.ToString());
        }

        private static void Skids()
        {
            VehicleTuning uno = Sim("zeppa_uno", 5).Tuning;
            float fast = Limit(uno, 1) * 1.8f;
            Result quick = Down("zeppa_uno", 5, 1, fast, Quick, 1f);
            Result slow = Down("zeppa_uno", 5, 1, fast, 3f, 1f);
            Check(quick.lockedSeconds > 0.15f && !quick.aids, "a car without ABS: a quick clutch locks the driven wheels (" + F(quick.lockedSeconds) + " s)");
            Check(slow.lockedSeconds < quick.lockedSeconds, "a slow one hardly does (" + F(slow.lockedSeconds) + " s)");
            Check(quick.wear == 0f && slow.wear == 0f, "a skid from the engine costs no tyres");
            Result sedan = Down("lindro_sedan", 5, 1, Limit(Sim("lindro_sedan", 5).Tuning, 1) * 1.8f, Quick, 1f);
            Check(sedan.lockedSeconds == 0f && sedan.aids, "a car with ABS and traction control keeps its wheels turning");
            Check(Down("zeppa_uno", 3, 1, fast, Quick, 1f).lockedSeconds == 0f, "at level 3 every car does");
            float super = Limit(Sim("velcore_fulmine", 5).Tuning, 2) * 1.5f;
            Result on = Down("velcore_fulmine", 5, 2, super, Quick, 1f, 0.15f);
            Result off = Down("velcore_fulmine", 5, 2, super, Quick, 1f, 0.15f, true);
            Check(on.aids && !off.aids && off.lockedSeconds > 0.1f, "a supercar with its aids off locks the rear wheels (" + F(off.lockedSeconds) + " s)");
            Check(off.slide > 25f && off.slide > on.slide * 1.5f, "and comes round in a wet bend (" + off.slide.ToString("0") + " degrees, with them on " + on.slide.ToString("0") + ")");
        }

        /// <summary>What did not change: the automatic looks after itself, and reverse stays blocked.</summary>
        private static void Protected()
        {
            VehicleTuning t = Sim("lindro_sedan", 5).Tuning;
            VehicleSimulator sim = Sim("lindro_sedan", 5);
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 40f));
            float most = 0f;
            for (int i = 0; i < 240; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, i % 80 < 40 ? 1f : 0f, 0f, 0f, false, false, i % 30 == 0 ? GearShift.Down : i % 30 == 15 ? GearShift.Gear1 : GearShift.Drive, GearMode.Automatic));
                most = Mathf.Max(most, s.gear > 0 ? t.Rpm(s.ForwardSpeed, s.gear) / t.redlineRpm : 0f);
            }
            Check(most < 1f && s.rpm <= t.redlineRpm, "the automatic never takes a gear that is too low (" + F(most) + ")");
            foreach (GearMode mode in new[] { GearMode.Automatic, GearMode.Sequential, GearMode.Manual })
            {
                s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 20f));
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, GearShift.Reverse, mode, 1f));
                Check(s.gear > 0 && sim.LastShift == GearAnswer.TooFast, mode + ": no reverse while driving forward fast");
            }
            s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 30f));
            s.gear = 5;
            s.byHand = true;
            s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, GearShift.Gear1, GearMode.Manual, 0f));
            Check(s.gear == 5 && sim.LastShift == GearAnswer.NeedsClutch, "full manual still needs the clutch");
        }

        private static void Heard()
        {
            VehicleSimulator sim = Sim("lindro_sedan", 5);
            VehicleTuning t = sim.Tuning;
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, Limit(t, 2) * 1.5f));
            s.gear = 5;
            s.byHand = true;
            s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, To(2), GearMode.Sequential));
            bool cut = false;
            bool open = false;
            for (int i = 0; i < 60; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, GearShift.None, GearMode.Sequential));
                VehicleSnapshot shown = VehicleSnapshot.From(s, default, 0f, sim.EngineLoad, false, sim.MostHeardRpm);
                Check(i < 59 || shown.rpm <= t.redlineRpm * 1.051f && s.rpm > shown.rpm, "an engine far past its limit is heard at its limit");
                float heard = CarSoundRules.Limiter(shown.rpm, t.redlineRpm, shown.load, i * Dt);
                cut |= i > 30 && heard < 1f;
                open |= i > 30 && heard == 1f;
            }
            Check(cut && open, "the limiter stutters, without throttle");
        }

        // ---------------------------------------------------------------- the connection

        private static void Connection()
        {
            foreach (string id in new[] { "zeppa_uno", "lindro_sedan", "velcore_fulmine", "astrel_kolos", "akkra_tractor" })
            {
                foreach (GearMode mode in new[] { GearMode.Sequential, GearMode.Manual })
                {
                    float same = Driven(id, mode, 0f, out int none, out int shifts, out float revs, out _);
                    Check(none == 0 && same == 0f && shifts >= 6 && revs > (id == "akkra_tractor" ? 1f : 1.1f), id + " " + mode + ": 150 ms of delay, a tenth of the messages lost, " + shifts + " downshifts up to " + F(revs)
                        + " redlines: the server agrees (" + none + " corrections)");
                    float largest = Driven(id, mode, 0.03f, out int some, out _, out _, out float apart);
                    Check(largest < 0.6f && apart < 1.5f, id + " " + mode + ": with a road that is a little wetter for the server " + some + " small corrections, the largest " + F(largest * 100f) + " cm");
                }
            }
        }

        /// <summary>Half a minute of speeding up and shifting down far too early, in bends too, as a driver sees it and as the server works it out.</summary>
        private static float Driven(string id, GearMode mode, float wetter, out int corrections, out int shifts, out float revs, out float apart)
        {
            const int Way = 5;
            VehicleSimulator here = Sim(id, 5, 0.5f);
            VehicleSimulator there = Sim(id, 5, 0.5f + wetter);
            VehicleTuning t = here.Tuning;
            VehicleState start = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, t.topSpeed * 0.6f));
            start.gear = (sbyte)(t.gears - 1);
            VehiclePredictor driver = new VehiclePredictor(here, start, 0);
            VehicleAuthority server = new VehicleAuthority(there, start);
            Queue<(int at, uint last)> up = new Queue<(int, uint)>();
            Queue<(int at, uint handled, VehicleState state)> down = new Queue<(int, uint, VehicleState)>();
            System.Random lost = new System.Random(8);
            apart = 0f;
            shifts = 0;
            revs = 0f;
            for (int i = 0; i < 1800; i++)
            {
                // Four seconds: throttle in a high gear, then down two or three at once with a quick or a slow foot.
                int step = i % 240;
                int round = i / 240;
                float foot = round % 2 == 0 ? 0.15f : 1f;
                int low = Mathf.Max(1, Lowest(t, driver.Current.ForwardSpeed) - 1 - round % 2);
                GearShift shift = step == 130 ? To(low) : step == 10 ? To(Mathf.Min(t.gears, Lowest(t, driver.Current.ForwardSpeed) + 1)) : GearShift.None;
                float pedal = mode != GearMode.Manual ? 0f : step >= 4 && step < 16 || step >= 124 && step < 136 ? 1f : step >= 136 ? Mathf.Clamp01(1f - (step - 136) * Dt / foot) : 0f;
                driver.Advance(Dt, new DrivingInput { throttle = step > 18 && step < 120 ? 1f : 0f, steer = round % 3 == 2 && step > 130 ? 0.3f : 0f, mode = mode, shift = shift, clutch = pedal });
                shifts += step == 132 && driver.Current.gear == low ? 1 : 0;
                revs = Mathf.Max(revs, driver.Current.rpm / t.redlineRpm);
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

        /// <summary>The lowest gear in which the engine stays below its limit at this speed.</summary>
        private static int Lowest(VehicleTuning t, float speed)
        {
            int gear = 1;
            while (gear < t.gears && t.Rpm(Mathf.Max(0f, speed), gear) > t.redlineRpm)
            {
                gear++;
            }
            return gear;
        }
    }
}
