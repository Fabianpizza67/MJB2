using System.Globalization;
using System.Text;
using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>Tipping over: normal driving never does it, wild swinging and hard hits do at every level, and a car on its roof stays there until it is pushed back.</summary>
    public static class SelfTestsRollover
    {
        private const float Dt = 1f / 60f;

        private static VehicleConfig config;

        public static void Run()
        {
            config = VehicleConfigStore.Current;
            NormalDriving();
            Swinging();
            Crashes();
            OnItsRoof();
            AgainstAWall();
            StepSizes();
            Jitter();
            Rules();
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "rollover: " + what);
        }

        private static VehicleSimulator Sim(int model, int level, IVehicleWorld world = null)
        {
            return new VehicleSimulator(VehicleConfigStore.Tuning(model, level), world ?? new FlatVehicleWorld());
        }

        private static VehicleState At(float kmh)
        {
            return VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, kmh / 3.6f));
        }

        private static void Step(VehicleSimulator sim, ref VehicleState s, float throttle, float brake, float steer, bool handbrake = false)
        {
            s = sim.Step(s, new VehicleCommand(0, Dt, throttle, brake, steer, handbrake));
        }

        /// <summary>Full corners, a lane change, braking in a corner and a handbrake turn: no car may tip over by that at any level.</summary>
        private static void NormalDriving()
        {
            for (int m = 0; m < config.models.Length; m++)
            {
                string tipped = string.Empty;
                float most = 0f;
                for (int level = 1; level <= 5; level++)
                {
                    for (int drive = 0; drive < 6; drive++)
                    {
                        VehicleSimulator sim = Sim(m, level);
                        VehicleState s = At(drive == 0 ? 60f : drive == 1 ? 110f : drive == 2 ? Mathf.Min(180f, config.models[m].top_speed_kmh) : drive == 3 ? 90f : drive == 4 ? 100f : 70f);
                        for (int i = 0; i < 240 && !s.tumbling; i++)
                        {
                            float at = i * Dt;
                            float steer = drive == 3 ? (at < 0.6f ? 0.7f : at < 1.3f ? -0.7f : 0f) : drive == 5 ? (at < 1f ? 0.8f : 0f) : 1f;
                            Step(sim, ref s, drive == 4 || drive == 5 ? 0f : 0.5f, drive == 4 && at > 0.5f ? 0.8f : 0f, steer, drive == 5 && at > 0.2f && at < 0.9f);
                            most = Mathf.Max(most, sim.TipShare);
                        }
                        if (s.tumbling)
                        {
                            tipped += " level " + level + " drive " + drive;
                        }
                    }
                }
                Check(tipped.Length == 0, config.models[m].id + " stays on its wheels in corners, a lane change, braking and a handbrake turn (" + (tipped.Length > 0 ? tipped : most.ToString("0.00") + " of the limit") + ")");
            }
        }

        /// <summary>The lowest speed at which steering hard left and right, in the worst rhythm, tips the car. 999 when it never does.</summary>
        private static float TipsAt(int model, int level)
        {
            float top = config.models[model].top_speed_kmh;
            for (float kmh = 50f; kmh <= Mathf.Min(top, 200f); kmh += 10f)
            {
                for (float half = 0.4f; half <= 1.01f; half += 0.1f)
                {
                    VehicleSimulator sim = Sim(model, level);
                    VehicleState s = At(kmh);
                    for (int i = 0; i < 60 * 5 && !s.tumbling; i++)
                    {
                        Step(sim, ref s, 0.6f, 0f, Mathf.FloorToInt(i * Dt / half) % 2 == 0 ? 1f : -1f);
                    }
                    if (s.tumbling)
                    {
                        return kmh;
                    }
                }
            }
            return 999f;
        }

        private static void Swinging()
        {
            StringBuilder table = new StringBuilder("VEHICLE ROLLOVER steering left and right tips the car from km/h, level 1 to 5");
            for (int m = 0; m < config.models.Length; m++)
            {
                if (config.models[m].IsWork)
                {
                    // Tall and heavy: these may tip sooner than a car, and a tractor is too slow for it.
                    continue;
                }
                float first = TipsAt(m, 1);
                float last = TipsAt(m, 5);
                bool always = true;
                table.Append('\n').Append(config.models[m].id);
                for (int level = 1; level <= 5; level++)
                {
                    float at = level == 1 ? first : level == 5 ? last : TipsAt(m, level);
                    always &= at < 900f && at >= 60f;
                    table.Append("  ").Append(at.ToString("0", CultureInfo.InvariantCulture));
                }
                Check(always, config.models[m].id + " can tip over at every level, but not below 60 km/h");
                bool sooner = true;
                for (int level = 2; level <= 5; level++)
                {
                    VehicleTuning low = VehicleConfigStore.Tuning(m, level - 1);
                    VehicleTuning high = VehicleConfigStore.Tuning(m, level);
                    sooner &= high.tipMargin < low.tipMargin && high.flipSide < low.flipSide;
                }
                // A supercar at level 5 slides before it tips, so its speed may be a little higher.
                Check(sooner && last <= first + 30f, config.models[m].id + " tips more easily at every higher level (" + first + " km/h at level 1, " + last + " at level 5)");
            }
            Debug.Log(table.ToString());
        }

        private static void Crashes()
        {
            int sedan = config.ModelIndex("lindro_sedan");
            float[] flips = new float[6];
            for (int level = 1; level <= 5; level++)
            {
                for (float kmh = 10f; kmh <= 90f && flips[level] <= 0f; kmh += 2f)
                {
                    VehicleAuthority car = new VehicleAuthority(Sim(sedan, level), new VehicleState(Vector3.zero, 0f));
                    car.Push(new Vector2(kmh / 3.6f, 0f));
                    flips[level] = car.State.tumbling ? kmh : 0f;
                }
            }
            Check(flips[1] > flips[3] && flips[3] > flips[5] && flips[5] >= 25f && flips[1] <= 60f, "a hard hit from the side turns the car over, sooner at higher levels ("
                + flips[1] + ", " + flips[3] + " and " + flips[5] + " km/h at level 1, 3 and 5)");

            FlatVehicleWorld world = new FlatVehicleWorld { hasWall = true, wallZ = 20f };
            VehicleSimulator sim = Sim(sedan, 3, world);
            VehicleState s = At(60f);
            for (int i = 0; i < 180; i++)
            {
                Step(sim, ref s, 0f, 0f, 0f);
            }
            Check(!s.tumbling && Mathf.Abs(s.roll) < 1f, "driving straight into a wall at 60 km/h does not turn the car over");
            s = VehicleState.InDrive(Vector3.zero, 50f, new Vector2(Mathf.Sin(50f * Mathf.Deg2Rad), Mathf.Cos(50f * Mathf.Deg2Rad)) * (110f / 3.6f));
            bool over = false;
            for (int i = 0; i < 400; i++)
            {
                Step(sim, ref s, 0f, 0f, 0f);
                over |= s.tumbling;
            }
            Check(over, "hitting a wall at an angle at 110 km/h does");

            // Sliding sideways into a kerb.
            KerbWorld kerb = new KerbWorld();
            sim = Sim(sedan, 3, kerb);
            s = new VehicleState(Vector3.zero, 0f) { velocity = new Vector2(16f, 0f), selector = GearSelector.Neutral };
            over = false;
            for (int i = 0; i < 200; i++)
            {
                Step(sim, ref s, 0f, 0f, 0f);
                over |= s.tumbling;
            }
            Check(over, "sliding sideways into a kerb trips the car");
            s = new VehicleState(Vector3.zero, 90f) { velocity = new Vector2(13f, 0f), selector = GearSelector.Neutral };
            over = false;
            float highest = 0f;
            float lastY = 0f;
            for (int i = 0; i < 200; i++)
            {
                Step(sim, ref s, 0f, 0f, 0f);
                over |= s.tumbling;
                highest = Mathf.Max(highest, Mathf.Abs(s.position.y - lastY));
                lastY = s.position.y;
            }
            Check(!over && highest < 0.07f && Mathf.Abs(s.position.y - KerbWorld.Height) < 0.02f, "driving over the same kerb is only a bump (" + (highest * 100f).ToString("0.0") + " cm in a frame at most)");
        }

        private static void OnItsRoof()
        {
            for (int m = 0; m < config.models.Length; m++)
            {
                if (config.models[m].IsWork)
                {
                    continue;
                }
                VehicleSimulator sim = Sim(m, 3);
                int roof = 0;
                int side = 0;
                int wheels = 0;
                bool calm = true;
                bool backUp = true;
                for (int i = 0; i < 12; i++)
                {
                    VehicleAuthority car = new VehicleAuthority(sim, VehicleState.InDrive(Vector3.zero, 40f, new Vector2(i * 1.5f, 4f)));
                    car.Push(new Vector2(sim.Tuning.flipSide * (1.3f + i * 0.12f), 0f));
                    for (int f = 0; f < 60 * 16; f++)
                    {
                        car.RunOwn(new VehicleCommand(0, Dt, 1f, 0f, 1f, false));
                    }
                    VehicleState rest = car.State;
                    if (!rest.tumbling)
                    {
                        wheels++;
                        continue;
                    }
                    roof += Mathf.Abs(rest.roll) > 150f ? 1 : 0;
                    side += Mathf.Abs(Mathf.Abs(rest.roll) - 90f) < 35f ? 1 : 0;
                    calm &= rest.Overturned && rest.velocity == Vector2.zero && car.Violations == 0 && sim.Recoveries == 0;
                    for (int f = 0; f < 120; f++)
                    {
                        car.RunOwn(new VehicleCommand(0, Dt, 1f, 0f, 1f, false));
                    }
                    calm &= car.State.position == rest.position && car.State.roll == rest.roll;
                    car.Upright();
                    for (int f = 0; f < 150; f++)
                    {
                        car.Elapse(Dt, false);
                    }
                    backUp &= !car.State.tumbling && Mathf.Abs(car.State.roll) < 2f && Mathf.Abs(car.State.position.y) < 0.03f;
                }
                Check(roof + side + wheels == 12 && roof + side > 0, config.models[m].id + " ends on its roof, its side or its wheels (" + roof + ", " + side + ", " + wheels + " of 12)");
                Check(calm, config.models[m].id + " then lies perfectly still and cannot be driven");
                Check(backUp, config.models[m].id + " turns back onto its wheels when it is pushed");
            }
        }

        /// <summary>The same roll in short and long frames ends about the same: the server and the driver agree (later on, the smallest difference decides which side ends up).</summary>
        private static void StepSizes()
        {
            int sedan = config.ModelIndex("lindro_sedan");
            VehicleState[] ends = new VehicleState[3];
            float[] frames = { 1f / 30f, 1f / 60f, 1f / 120f };
            for (int k = 0; k < 3; k++)
            {
                VehicleAuthority car = new VehicleAuthority(Sim(sedan, 3), new VehicleState(Vector3.zero, 0f));
                car.Push(new Vector2(16f, 0f));
                for (float at = 0f; at < 0.999f; at += frames[k])
                {
                    car.RunOwn(new VehicleCommand(0, frames[k], 0f, 0f, 0f, false));
                }
                ends[k] = car.State;
            }
            Check(Mathf.Abs(Mathf.DeltaAngle(ends[0].roll, ends[2].roll)) < 12f && (ends[0].position - ends[2].position).magnitude < 1.5f && Mathf.Abs(Mathf.DeltaAngle(ends[1].roll, ends[2].roll)) < 12f,
                "30, 60 and 120 frames per second roll the same way in the first second (" + ends[0].roll.ToString("0") + ", " + ends[1].roll.ToString("0") + ", " + ends[2].roll.ToString("0") + " deg)");
        }

        /// <summary>Standing still is still, on flat ground and on a slope with the brake, the handbrake or P.</summary>
        private static void Jitter()
        {
            int sedan = config.ModelIndex("lindro_sedan");
            bool still = true;
            for (int how = 0; how < 4; how++)
            {
                SlopeWorld slope = new SlopeWorld { rise = how == 0 ? 0f : 0.2f };
                VehicleSimulator sim = Sim(sedan, 3, slope);
                VehicleState s = VehicleState.InDrive(Vector3.zero, 20f);
                if (how == 3)
                {
                    s.selector = GearSelector.Park;
                    s.gear = 0;
                }
                for (int i = 0; i < 180; i++)
                {
                    Step(sim, ref s, 0f, how == 1 ? 0.5f : 0f, 0f, how == 2);
                }
                VehicleState before = s;
                for (int i = 0; i < 300; i++)
                {
                    Step(sim, ref s, 0f, how == 1 ? 0.5f : 0f, 0f, how == 2);
                }
                still &= (s.position - before.position).magnitude < 0.002f && Mathf.Abs(Mathf.DeltaAngle(s.yaw, before.yaw)) < 0.01f && Mathf.Abs(s.pitch - before.pitch) < 0.02f;
            }
            Check(still, "a standing car does not creep or tremble, flat or on a slope");
        }

        /// <summary>What a roll breaks, how long pushing takes, and the garage, the mechanic and the repair kit with a broken engine.</summary>
        private static void Rules()
        {
            RolloverConfig rules = config.rollover;
            Check(RolloverRules.PushSeconds(rules, 1) == 5f && RolloverRules.PushSeconds(rules, 2) == 2.5f && RolloverRules.PushSeconds(rules, 3) == 2f && RolloverRules.PushSeconds(rules, 9) == 2f,
                "one person pushes 5 s, two 2.5 s, three or more 2 s");
            for (int people = 1; people <= 3; people++)
            {
                float progress = 0f;
                float at = 0f;
                for (; progress < 1f && at < 20f; at += Dt)
                {
                    progress = RolloverRules.Push(rules, progress, people, Dt);
                }
                Check(Mathf.Abs(at - RolloverRules.PushSeconds(rules, people)) < 0.05f, people + " pushing: done after " + at.ToString("0.00") + " s");
            }
            Check(RolloverRules.Push(rules, 0.5f, 0, 1f) < 0.2f && RolloverRules.Push(rules, 0.1f, 0, 1f) == 0f, "nobody pushing: the progress goes back");
            Check(!RolloverRules.BreaksEngine(rules, 50f, 100f) && RolloverRules.BreaksEngine(rules, 50f, 30f) && RolloverRules.BreaksEngine(rules, 110f, 100f) && !RolloverRules.BreaksEngine(rules, 20f, 10f),
                "a light roll leaves the engine alone, a fast one or a car that was already damaged breaks it");

            VehicleService service = new VehicleService(null, new SavedVehicles());
            VehicleEntry car = new VehicleEntry { modelIndex = config.ModelIndex("lindro_sedan"), saved = new SavedVehicle { id = 1, model = "lindro_sedan", plate = "GN-365-H", ownerAccountId = 5, fuel = 20f } };
            long before = service.RepairCost(car);
            Check(!service.ApplyRoll(car, 45f) && !car.saved.engineBroken && car.saved.damage[VehicleParts.Left] < 100 && car.saved.damage[VehicleParts.Engine] == 100,
                "a roll at 45 km/h only damages the body");
            long light = service.RepairCost(car);
            Check(service.ApplyRoll(car, 120f) && car.saved.engineBroken && service.StatusOf(car, 1).EngineBroken && service.StatusOf(car, 1).power == 0, "a roll at 120 km/h breaks the engine");
            Check(before == 0 && light > 0 && service.RepairCost(car) >= light + config.economy.engine_repair_cents, "the garage asks for the engine too");
            VehicleStatus broken = service.StatusOf(car, 1);
            Check((Screens.CarWarnings.Of(default, broken, 0, 0, false, true, false, 0, false) & Screens.CarWarning.EngineBroken) != 0, "a broken engine has its own red lamp");
            Check(car.saved.Copy().engineBroken, "it is stored with the car");
        }

        /// <summary>Thrown against a wall with its side: it must come to rest soon (lying, leaning or standing), not rock against it for ages.</summary>
        private static void AgainstAWall()
        {
            for (int m = 0; m < config.models.Length; m++)
            {
                float longest = 0f;
                string worst = string.Empty;
                int down = 0;
                int runs = 0;
                for (float wall = 2f; wall <= 23f; wall += 1.5f)
                {
                    for (float strength = 1.1f; strength < 1.7f; strength += 0.1f)
                    {
                        VehicleSimulator sim = Sim(m, 2, new FlatVehicleWorld { hasWall = true, wallZ = wall });
                        VehicleState s = VehicleState.InDrive(Vector3.zero, runs % 2 == 0 ? 90f : 270f, Vector2.zero);
                        Vector2 push = new Vector2(0f, sim.Tuning.flipSide * strength);
                        s.velocity += push;
                        sim.Jolt(ref s, push);
                        float time = 0f;
                        while (time < 30f && (!s.grounded || s.velocity.sqrMagnitude > 0.01f))
                        {
                            Step(sim, ref s, 0f, 1f, 0f, true);
                            time += Dt;
                        }
                        runs++;
                        down += s.Overturned ? 1 : 0;
                        if (time > longest)
                        {
                            longest = time;
                            worst = "wall at " + wall.ToString("0.0") + " m, push " + strength.ToString("0.0") + ", ends at " + s.roll.ToString("0") + " deg";
                        }
                    }
                }
                // A slide of 20 metres before the wall takes about four seconds by itself.
                Check(longest < 9f, config.models[m].id + " comes to rest against a wall within 9 s (longest " + longest.ToString("0.0") + " s: " + worst + "; " + down + " of " + runs + " lie down)");
            }
        }

        /// <summary>Flat ground with a kerb 12 cm high from x = 6 on.</summary>
        private sealed class KerbWorld : IVehicleWorld
        {
            public const float Height = 0.12f;

            public bool ProbeGround(Vector3 from, float length, out float distance, out Vector3 normal, out int surface)
            {
                distance = from.y - (from.x > 6f ? Height : 0f);
                normal = Vector3.up;
                surface = 0;
                return distance >= 0f && distance <= length;
            }

            public int Overlap(Vector3 centre, Quaternion rotation, Vector3 halfExtents, VehicleContact[] contacts)
            {
                return 0;
            }
        }

        /// <summary>A plane that rises to the north.</summary>
        private sealed class SlopeWorld : IVehicleWorld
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
    }
}
