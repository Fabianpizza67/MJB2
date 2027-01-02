using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Driving off with full manual gears: slowly letting the clutch up against dropping it, every car and truck, forward and in reverse, with
    /// and without throttle, uphill and with a loaded trailer, with a key and with a pedal on a wheel.
    /// </summary>
    public static class SelfTestsClutch
    {
        private const float Dt = 1f / 60f;
        private const float Slow = 2.2f;
        private const float Dropped = 0.05f;

        private static VehicleConfig config;

        private struct Outcome
        {
            public bool stalled;
            public float kmh;
            public float back;
            public float hardest;
        }

        public static void Run()
        {
            config = VehicleConfigStore.Current;
            SlowOrFast();
            Rolling();
            Uphill();
            Loaded();
            KeyPedal();
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "clutch: " + what);
        }

        private sealed class Hill : IVehicleWorld
        {
            public float rise;

            public bool ProbeGround(Vector3 from, float length, out float distance, out Vector3 normal, out int surface)
            {
                distance = from.y - from.z * rise;
                normal = new Vector3(0f, 1f, -rise).normalized;
                surface = 0;
                return distance >= 0f && distance <= length;
            }

            public int Overlap(Vector3 centre, Quaternion rotation, Vector3 halfExtents, VehicleContact[] contacts)
            {
                return 0;
            }
        }

        private static VehicleSimulator Sim(string model, float rise = 0f, string trailer = null, float tonnes = 0f)
        {
            config = config ?? VehicleConfigStore.Current;
            int index = config.ModelIndex(model);
            VehicleSimulator sim = new VehicleSimulator(VehicleConfigStore.Tuning(index, 3), new Hill { rise = rise });
            if (trailer != null)
            {
                sim.Rig = VehicleRig.Of(config.models[index], 0f, config.models[config.ModelIndex(trailer)], tonnes * 1000f);
            }
            return sim;
        }

        /// <summary>Stands still idling in the gear with the clutch down and the handbrake on; then the clutch comes up in this many seconds
        /// (below 0: as the key does it) with this much throttle.</summary>
        private static Outcome DriveOff(VehicleSimulator sim, int gear, float seconds, float throttle, float after = 3f, bool uphill = false)
        {
            VehicleState s = new VehicleState(Vector3.zero, 0f);
            s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, true, false, gear < 0 ? GearShift.Reverse : (GearShift)((int)GearShift.Gear1 + gear - 1), GearMode.Manual, 1f));
            for (float t = 0f; t < 1.5f; t += Dt)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, throttle, 0f, 0f, true, false, GearShift.None, GearMode.Manual, 1f));
            }
            Outcome o = default;
            float pedal = 1f;
            float start = s.position.z;
            float before = 0f;
            for (float t = 0f; t < Mathf.Abs(seconds) + after; t += Dt)
            {
                bool drivingOff = sim.Tuning.Rpm(s.ForwardSpeed, s.gear) < sim.Tuning.idleRpm;
                pedal = seconds < 0f ? GearInput.KeyPedal(pedal, false, drivingOff, Dt) : Mathf.MoveTowards(pedal, 0f, Dt / seconds);
                // The handbrake is let go when the clutch bites, as one does on a hill.
                bool handbrake = VehicleSimulator.Grip(pedal) < 0.45f && uphill;
                s = sim.Step(s, new VehicleCommand(0, Dt, throttle, 0f, 0f, handbrake, false, GearShift.None, GearMode.Manual, pedal));
                float speed = s.ForwardSpeed * (gear < 0 ? -1f : 1f);
                o.hardest = Mathf.Max(o.hardest, (speed - before) / Dt);
                before = speed;
                o.back = Mathf.Max(o.back, (start - s.position.z) * (gear < 0 ? -1f : 1f));
                if (s.stalled)
                {
                    o.stalled = true;
                    break;
                }
            }
            o.kmh = s.ForwardSpeed * 3.6f * (gear < 0 ? -1f : 1f);
            return o;
        }

        private static string Say(in Outcome o)
        {
            return o.stalled ? "stalled" : o.kmh.ToString("0.0") + " km/h";
        }

        private static void SlowOrFast()
        {
            for (int m = 0; m < config.models.Length; m++)
            {
                string id = config.models[m].id;
                VehicleSimulator sim = Sim(id);
                if (sim.Tuning.electric || sim.Tuning.gears < 2)
                {
                    continue;
                }
                for (int gear = 1; gear >= -1; gear -= 2)
                {
                    string where = id + (gear < 0 ? " reverse" : " first");
                    float idles = sim.Tuning.idleRpm / sim.Tuning.Rpm(1f, gear) * 3.6f;
                    Outcome slow = DriveOff(sim, gear, Slow, 0f);
                    Check(!slow.stalled && slow.kmh > idles * 0.8f && slow.kmh < idles * 1.2f, where + ": slowly, no throttle: creeps off at idle speed (" + Say(slow) + ", idle is " + idles.ToString("0.0") + ")");
                    Outcome fast = DriveOff(sim, gear, Dropped, 0f);
                    // The lowest gear of a tractor walks slower than a person: nothing stops its engine there.
                    Check(fast.stalled || idles < 3.5f, where + ": dropped without throttle stalls (" + Say(fast) + ")");
                    Outcome key = DriveOff(sim, gear, -2f, 0f);
                    Check(!key.stalled && key.kmh > idles * 0.8f, where + ": with the key, no throttle (" + Say(key) + ")");
                    Outcome helped = DriveOff(sim, gear, 0.7f, 0.25f);
                    Check(!helped.stalled && helped.kmh > idles, where + ": a bit of throttle allows a quicker foot (" + Say(helped) + ")");
                }
                Outcome sixth = DriveOff(sim, sim.Tuning.gears, 1f, 0f);
                Check(sixth.stalled, id + ": the highest gear stalls (" + Say(sixth) + ")");
            }
        }

        private static void Rolling()
        {
            VehicleSimulator sim = Sim("lindro_sedan");
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 1.8f));
            s.rpm = sim.Tuning.idleRpm;
            for (float t = 0f; t < 4f; t += Dt)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, GearShift.None, GearMode.Manual, 0f));
            }
            float creep = s.ForwardSpeed;
            Check(!s.stalled && creep > 1f, "creeping goes on with the feet off all pedals (" + (creep * 3.6f).ToString("0.0") + " km/h)");
            VehicleState halted = s;
            for (float t = 0f; t < 2f; t += Dt)
            {
                halted = sim.Step(halted, new VehicleCommand(0, Dt, 0f, 0.6f, 0f, false, false, GearShift.None, GearMode.Manual, 0f));
            }
            Check(halted.stalled && halted.velocity == Vector2.zero, "braking to a stop with the clutch up stalls");
            for (float t = 0f; t < 2f; t += Dt)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0.6f, 0f, false, false, GearShift.None, GearMode.Manual, 1f));
            }
            Check(!s.stalled && s.velocity == Vector2.zero && s.rpm > sim.Tuning.idleRpm * 0.95f, "braking to a stop with the clutch down idles");
            VehicleState half = s;
            for (float t = 0f; t < 3f; t += Dt)
            {
                half = sim.Step(half, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, GearShift.None, GearMode.Manual, 0.55f));
            }
            Check(!half.stalled && half.ForwardSpeed > 0.5f, "held where it bites the car gets going too (" + (half.ForwardSpeed * 3.6f).ToString("0.0") + " km/h)");
        }

        private static void Uphill()
        {
            foreach (string id in new[] { "zeppa_uno", "lindro_familia", "lindro_sedan" })
            {
                VehicleSimulator sim = Sim(id, 0.1f);
                Outcome flat = DriveOff(Sim(id), 1, 1f, 0f);
                Outcome bare = DriveOff(sim, 1, 1f, 0f, 3f, true);
                Outcome helped = DriveOff(sim, 1, Slow, 0.35f, 3f, true);
                Check(!helped.stalled && helped.kmh > 4f && helped.back < 0.3f, id + ": up a slope of 10 % with throttle (" + Say(helped) + ", rolled back " + helped.back.ToString("0.00") + " m)");
                Check(bare.stalled || bare.kmh < flat.kmh || bare.hardest < flat.hardest, id + ": uphill is harder than flat (" + Say(bare) + " against " + Say(flat) + ")");
            }
        }

        private static void Loaded()
        {
            float tonnes = config.models[config.ModelIndex("trailer_box")].load_kg / 1000f;
            VehicleSimulator full = Sim("astrel_titan", 0f, "trailer_box", tonnes);
            Outcome slow = DriveOff(full, 1, 3.5f, 0f, 4f);
            Outcome alone = DriveOff(Sim("astrel_titan"), 1, 1f, 0f);
            Outcome quick = DriveOff(full, 1, 1f, 0f);
            Check(!slow.stalled && slow.kmh > 1f, "truck with " + tonnes.ToString("0") + " tonnes: very slowly it moves without throttle (" + Say(slow) + ")");
            Check(!alone.stalled && quick.stalled, "truck: what works without a trailer stalls with a full one (" + Say(alone) + ", " + Say(quick) + ")");
            Outcome hill = DriveOff(Sim("astrel_titan", 0.05f, "trailer_box", tonnes), 1, 3f, 0.6f, 4f, true);
            Check(!hill.stalled && hill.kmh > 1f && hill.back < 0.5f, "truck: full, up a slope of 5 % with throttle (" + Say(hill) + ", rolled back " + hill.back.ToString("0.00") + " m)");
        }

        private static void KeyPedal()
        {
            float now = 0f;
            float down = 0f;
            while (now < 1f)
            {
                now = GearInput.KeyPedal(now, true, true, Dt);
                down += Dt;
            }
            float off = 0f;
            while (now > 0f)
            {
                now = GearInput.KeyPedal(now, false, true, Dt);
                off += Dt;
            }
            now = 1f;
            float moving = 0f;
            while (now > 0f)
            {
                now = GearInput.KeyPedal(now, false, false, Dt);
                moving += Dt;
            }
            Check(down < 0.2f && off > 1f && off < 2f && moving < 0.35f, "the key: down " + down.ToString("0.00") + " s, up when driving off " + off.ToString("0.00") + " s, up between gears " + moving.ToString("0.00") + " s");
        }

        /// <summary>The clutch pedal of a T248-like wheel: rests at the high end, 16 bits.</summary>
        public static void Pedal()
        {
            using (TestWheelDevice wheel = new TestWheelDevice("Clutch test", 0x044F, 0xB696, 1f, 0, "x", "rz", "y", "slider"))
            {
                VehicleWheelInput.Instance.Attach();
                if (VehicleWheelInput.Instance.Device != wheel.Device)
                {
                    Check(false, "the pretend wheel is in use");
                    return;
                }
                ClutchPedal.Forget();
                try
                {
                    // Set is pressed before the wheel has sent anything.
                    ClutchPedal.StartLearning();
                    ClutchPedal.Learn();
                    wheel.Send(("x", 0.5f));
                    ClutchPedal.Learn();
                    ClutchPedal.Learn();
                    Check(ClutchPedal.Learning && !ClutchPedal.IsSet, "the setup does not take the first report of the wheel for a pedal");
                    // Not quite to the floor, and it does not come back all the way.
                    foreach (float share in new[] { 0.7f, 0.3f, 0.08f, 0.5f, 0.98f })
                    {
                        wheel.Send(("slider", share));
                        ClutchPedal.Learn();
                    }
                    Check(ClutchPedal.IsSet && !ClutchPedal.Learning, "the setup finds the clutch pedal");
                    wheel.Send(("slider", 0.98f));
                    float released = ClutchPedal.Read();
                    wheel.Send(("slider", 0.08f));
                    float pressed = ClutchPedal.Read();
                    Check(released == 0f && pressed > 0.999f, "released is 0 and pressed is 1 (" + released.ToString("0.000") + ", " + pressed.ToString("0.000") + ")");
                    wheel.Send(("slider", 0f));
                    ClutchPedal.Read();
                    wheel.Send(("slider", 0.08f));
                    float below = ClutchPedal.Read();
                    float last = 1f;
                    float biggest = 0f;
                    bool falls = true;
                    int between = 0;
                    for (int i = 0; i <= 200; i++)
                    {
                        wheel.Send(("slider", i / 200f));
                        float grip = VehicleSimulator.Grip(ClutchPedal.Read());
                        falls &= i == 0 ? grip == 0f : grip >= 1f - last - 0.0001f;
                        biggest = Mathf.Max(biggest, grip - (1f - last));
                        between += grip > 0f && grip < 1f ? 1 : 0;
                        last = 1f - grip;
                    }
                    Check(below < 1f && falls && last == 0f && between > 110 && biggest < 0.02f, "over the whole way of the pedal the clutch closes evenly, open at the floor and closed at the top ("
                        + between + " of 200 steps bite, largest step " + biggest.ToString("0.000") + ")");
                    foreach (float seconds in new[] { Slow, Dropped })
                    {
                        VehicleSimulator sim = Sim("lindro_sedan");
                        VehicleState s = new VehicleState(Vector3.zero, 0f);
                        wheel.Send(("slider", 0f));
                        s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, GearShift.Gear1, GearMode.Manual, ClutchPedal.Read()));
                        for (float t = -1f; t < seconds + 2f; t += Dt)
                        {
                            wheel.Send(("slider", Mathf.Clamp01(t / seconds)));
                            s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, GearShift.None, GearMode.Manual, ClutchPedal.Read()));
                        }
                        Check(s.stalled == (seconds < 1f) && (s.stalled || s.ForwardSpeed > 1f), "the pedal let up in " + seconds.ToString("0.00") + " s " + (seconds < 1f ? "stalls" : "creeps off"));
                    }
                }
                finally
                {
                    ClutchPedal.StopLearning();
                    ClutchPedal.Forget();
                }
            }
        }
    }
}
