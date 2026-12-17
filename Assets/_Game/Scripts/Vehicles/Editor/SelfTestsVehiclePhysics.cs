using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// The car simulation on a flat test world: no NaN or explosion for any model, level, surface, weather or input; top speeds,
    /// braking distances and grip behave as the levels promise; walls stop cars at any speed; reverse works.
    /// </summary>
    public static class SelfTestsVehiclePhysics
    {
        private const float Dt = 1f / 60f;

        public static void Run()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            Stability(config);
            TopSpeeds(config);
            Braking(config);
            Cornering(config);
            Walls(config);
            Reverse(config);
            Damaged(config);
            Determinism(config);
        }

        private static VehicleSimulator Sim(int model, int level, float wetness, IVehicleWorld world = null, int surface = 0)
        {
            FlatVehicleWorld flat = world as FlatVehicleWorld;
            if (world == null)
            {
                flat = new FlatVehicleWorld { surface = surface };
                world = flat;
            }
            return new VehicleSimulator(VehicleConfigStore.Tuning(model, level), world) { Wetness = wetness };
        }

        private static VehicleState Drive(VehicleSimulator sim, VehicleState s, float seconds, float throttle, float brake, float steer, bool handbrake, ref float maxSpeed)
        {
            int frames = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < frames; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, throttle, brake, steer, handbrake));
                maxSpeed = Mathf.Max(maxSpeed, s.velocity.magnitude);
            }
            return s;
        }

        private static void Stability(VehicleConfig config)
        {
            bool allFinite = true;
            bool noRecoveries = true;
            bool withinTop = true;
            bool bodyCalm = true;
            string worst = string.Empty;
            System.Random random = new System.Random(7);
            for (int m = 0; m < config.models.Length; m++)
            {
                for (int level = 1; level <= 5; level++)
                {
                    for (int surface = 0; surface < config.surfaces.Length; surface += 2)
                    {
                        for (int wet = 0; wet <= 1; wet++)
                        {
                            VehicleSimulator sim = Sim(m, level, wet, null, surface);
                            VehicleState s = new VehicleState(Vector3.zero, 0f);
                            float max = 0f;
                            s = Drive(sim, s, 12f, 1f, 0f, 0f, false, ref max);
                            s = Drive(sim, s, 3f, 1f, 0f, 1f, false, ref max);
                            s = Drive(sim, s, 2f, 0f, 1f, -1f, false, ref max);
                            s = Drive(sim, s, 2f, 0.6f, 0f, 1f, true, ref max);
                            // Random input, also absurdly long frames (cut into commands of at most 50 ms).
                            for (int i = 0; i < 600; i++)
                            {
                                float seconds = i % 50 == 0 ? 0.05f : Dt;
                                s = sim.Step(s, new VehicleCommand(0, seconds, (float)random.NextDouble(), random.NextDouble() < 0.2 ? 1f : 0f,
                                    (float)random.NextDouble() * 2f - 1f, random.NextDouble() < 0.1));
                                max = Mathf.Max(max, s.velocity.magnitude);
                                bodyCalm &= Mathf.Abs(s.pitch) < 29f && Mathf.Abs(s.roll) < 29f;
                            }
                            allFinite &= s.IsFinite();
                            noRecoveries &= sim.Recoveries == 0;
                            if (max > sim.Tuning.topSpeed * 1.16f)
                            {
                                withinTop = false;
                                worst = config.models[m].id + " level " + level + " reached " + (max * 3.6f).ToString("0") + " km/h";
                            }
                        }
                    }
                }
            }
            SelfTests.Check(allFinite, "Vehicles: every model, level, surface and weather stays finite (no NaN) with any input");
            SelfTests.Check(noRecoveries, "Vehicles: the simulation never had to throw away a broken state");
            SelfTests.Check(withinTop, "Vehicles: no car goes faster than its top speed (+16% slack) on flat ground. " + worst);
            SelfTests.Check(bodyCalm, "Vehicles: pitch and roll stay below 29 degrees on flat ground");
        }

        private static void TopSpeeds(VehicleConfig config)
        {
            int superIndex = config.ModelIndex("velcore_fulmine");
            int cheapIndex = config.ModelIndex("zeppa_uno");
            SelfTests.Check(superIndex >= 0 && cheapIndex >= 0, "Vehicles: the default models exist");
            if (superIndex < 0 || cheapIndex < 0)
            {
                return;
            }
            float max = 0f;
            VehicleSimulator sim = Sim(superIndex, 1, 0f);
            VehicleState s = Drive(sim, new VehicleState(Vector3.zero, 0f), 60f, 1f, 0f, 0f, false, ref max);
            float kmh = s.ForwardSpeed * 3.6f;
            SelfTests.Check(kmh > 240f && kmh < 256f, "Vehicles: the supercar tops out at about 250 km/h (" + kmh.ToString("0") + ")");

            max = 0f;
            sim = Sim(cheapIndex, 3, 0f);
            s = new VehicleState(Vector3.zero, 0f);
            float time = 0f;
            while (s.ForwardSpeed < 100f / 3.6f && time < 30f)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 1f, 0f, 0f, false));
                time += Dt;
            }
            Debug.Log("VEHICLE PHYSICS zeppa_uno 0-100 km/h at level 3: " + time.ToString("0.0") + " s; velcore_fulmine top speed " + kmh.ToString("0") + " km/h");
            SelfTests.Check(time > 7f && time < 16f, "Vehicles: the cheap car needs 7-16 s to 100 km/h (" + time.ToString("0.0") + " s)");
            s = Drive(sim, s, 40f, 1f, 0f, 0f, false, ref max);
            SelfTests.Check(s.gear > 1, "Vehicles: the automatic gearbox shifts up (gear " + s.gear + ")");
            SelfTests.Check(s.rpm > 1000f && s.rpm <= sim.Tuning.redlineRpm + 1f, "Vehicles: engine speed stays between idle and redline");
        }

        private static float BrakingDistance(int model, int level, float wetness)
        {
            VehicleSimulator sim = Sim(model, level, wetness);
            VehicleState s = new VehicleState(Vector3.zero, 0f) { velocity = new Vector2(0f, 100f / 3.6f) };
            float start = s.position.z;
            for (int i = 0; i < 2000 && s.velocity.sqrMagnitude > 0.0001f; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 1f, 0f, false));
            }
            return s.position.z - start;
        }

        private static void Braking(VehicleConfig config)
        {
            int model = config.ModelIndex("lindro_sedan");
            float dry1 = BrakingDistance(model, 1, 0f);
            float dry5 = BrakingDistance(model, 5, 0f);
            float wet1 = BrakingDistance(model, 1, 1f);
            float wet5 = BrakingDistance(model, 5, 1f);
            SelfTests.Check(dry1 > 25f && dry1 < 45f, "Vehicles: level 1 stops from 100 km/h in 25-45 m dry (" + dry1.ToString("0.0") + " m)");
            SelfTests.Check(dry5 > dry1 * 1.15f, "Vehicles: level 5 brakes longer than level 1 (" + dry5.ToString("0.0") + " vs " + dry1.ToString("0.0") + " m)");
            SelfTests.Check(wet1 > dry1 && wet5 > dry5, "Vehicles: wet roads lengthen braking at every level");
            Debug.Log("VEHICLE PHYSICS braking 100-0 km/h, lindro_sedan: level 1 dry " + dry1.ToString("0.0") + " m, wet " + wet1.ToString("0.0")
                + " m; level 5 dry " + dry5.ToString("0.0") + " m, wet " + wet5.ToString("0.0") + " m");
            SelfTests.Check(wet5 / dry5 > wet1 / dry1, "Vehicles: level 5 feels the rain more than level 1 ("
                + (wet5 / dry5).ToString("0.00") + "x vs " + (wet1 / dry1).ToString("0.00") + "x)");
        }

        /// <summary>Highest sideways acceleration at full lock at a steady 60 km/h, in g.</summary>
        private static float SkidPad(int model, int level, float wetness)
        {
            VehicleSimulator sim = Sim(model, level, wetness);
            VehicleState s = new VehicleState(Vector3.zero, 0f) { velocity = new Vector2(0f, 60f / 3.6f) };
            float best = 0f;
            for (int i = 0; i < 300; i++)
            {
                float throttle = s.velocity.magnitude < 60f / 3.6f ? 0.6f : 0f;
                s = sim.Step(s, new VehicleCommand(0, Dt, throttle, 0f, 1f, false));
                if (i > 120)
                {
                    best = Mathf.Max(best, Mathf.Abs(s.yawRate * s.velocity.magnitude) / VehicleTuning.Gravity);
                }
            }
            return best;
        }

        private static void Cornering(VehicleConfig config)
        {
            int model = config.ModelIndex("lindro_sedan");
            float dry = SkidPad(model, 3, 0f);
            float wet = SkidPad(model, 3, 1f);
            float dry1 = SkidPad(model, 1, 0f);
            float dry5 = SkidPad(model, 5, 0f);
            Debug.Log("VEHICLE PHYSICS skid pad at 60 km/h, lindro_sedan: level 1 " + dry1.ToString("0.00") + " g, level 3 " + dry.ToString("0.00")
                + " g (wet " + wet.ToString("0.00") + " g), level 5 " + dry5.ToString("0.00") + " g");
            SelfTests.Check(dry > 0.6f && dry < 1.6f, "Vehicles: a normal car corners at 0.6-1.6 g dry (" + dry.ToString("0.00") + " g)");
            SelfTests.Check(wet < dry * 0.95f, "Vehicles: rain reduces cornering grip (" + wet.ToString("0.00") + " vs " + dry.ToString("0.00") + " g)");
            SelfTests.Check(dry1 > dry5, "Vehicles: level 1 grips more than level 5 (" + dry1.ToString("0.00") + " vs " + dry5.ToString("0.00") + " g)");
        }

        private static void Walls(VehicleConfig config)
        {
            for (int speed = 50; speed <= 250; speed += 200)
            {
                FlatVehicleWorld world = new FlatVehicleWorld { hasWall = true, wallZ = 40f };
                VehicleSimulator sim = Sim(config.ModelIndex("velcore_fulmine"), 1, 0f, world);
                VehicleState s = new VehicleState(Vector3.zero, 0f) { velocity = new Vector2(0f, speed / 3.6f) };
                float impact = 0f;
                for (int i = 0; i < 240; i++)
                {
                    s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false));
                    impact = Mathf.Max(impact, sim.LastImpact);
                }
                float front = s.position.z + sim.Tuning.length * 0.5f;
                SelfTests.Check(front <= 40.05f, "Vehicles: a car at " + speed + " km/h does not pass through a wall (front at " + front.ToString("0.00") + ")");
                SelfTests.Check(Mathf.Abs(s.velocity.y) < 2f, "Vehicles: after hitting a wall at " + speed + " km/h the car has stopped");
                SelfTests.Check(impact > speed / 3.6f * 0.8f, "Vehicles: the wall hit at " + speed + " km/h is reported as an impact (" + (impact * 3.6f).ToString("0") + " km/h)");
            }
        }

        private static void Reverse(VehicleConfig config)
        {
            VehicleSimulator sim = Sim(config.ModelIndex("zeppa_uno"), 1, 0f);
            float max = 0f;
            VehicleState s = Drive(sim, new VehicleState(Vector3.zero, 0f), 6f, 0f, 1f, 0f, false, ref max);
            SelfTests.Check(s.gear < 0, "Vehicles: holding the brake while standing selects reverse");
            SelfTests.Check(s.ForwardSpeed < -5f && s.ForwardSpeed > -VehicleTuning.ReverseTopSpeed * 1.21f,
                "Vehicles: reverse drives backwards at most about 30 km/h (" + (s.ForwardSpeed * 3.6f).ToString("0") + ")");
            s = Drive(sim, s, 4f, 1f, 0f, 0f, false, ref max);
            SelfTests.Check(s.gear > 0 && s.ForwardSpeed > 3f, "Vehicles: throttle after reversing stops and drives forward again");
            s = Drive(sim, s, 3f, 0f, 0f, 0f, true, ref max);
            SelfTests.Check(s.velocity.sqrMagnitude < 0.0001f, "Vehicles: a braked car stands perfectly still");
        }

        private static void Damaged(VehicleConfig config)
        {
            VehicleSimulator sim = Sim(config.ModelIndex("lindro_sedan"), 3, 0f);
            sim.Condition = new VehicleCondition { power = 0f, pull = 0f, topSpeed = 1f };
            float max = 0f;
            VehicleState s = Drive(sim, new VehicleState(Vector3.zero, 0f), 5f, 1f, 0f, 0f, false, ref max);
            SelfTests.Check(max < 0.01f, "Vehicles: without fuel or engine the car does not move");
            sim.Condition = new VehicleCondition { power = 1f, pull = 1f, topSpeed = 1f };
            s = Drive(sim, new VehicleState(Vector3.zero, 0f), 8f, 0.7f, 0f, 0f, false, ref max);
            SelfTests.Check(s.position.x > 1f, "Vehicles: a damaged front pulls the car to one side (" + s.position.x.ToString("0.0") + " m)");
            sim.Condition = new VehicleCondition { power = 0.4f, pull = 0f, topSpeed = 0.5f };
            max = 0f;
            Drive(sim, new VehicleState(Vector3.zero, 0f), 40f, 1f, 0f, 0f, false, ref max);
            SelfTests.Check(max < sim.Tuning.topSpeed * 0.55f, "Vehicles: damaged wheels lower the top speed");
        }

        private static void Determinism(VehicleConfig config)
        {
            VehicleSimulator a = Sim(config.ModelIndex("astrel_terra"), 4, 0.5f);
            VehicleSimulator b = Sim(config.ModelIndex("astrel_terra"), 4, 0.5f);
            VehicleState sa = new VehicleState(Vector3.zero, 30f);
            VehicleState sb = sa;
            System.Random random = new System.Random(3);
            for (int i = 0; i < 500; i++)
            {
                VehicleCommand c = new VehicleCommand(0, Dt, (float)random.NextDouble(), 0f, (float)random.NextDouble() * 2f - 1f, false);
                sa = a.Step(sa, c);
                sb = b.Step(sb, c);
            }
            SelfTests.Check(sa.position == sb.position && sa.yaw == sb.yaw, "Vehicles: the same commands give exactly the same result (prediction can match)");
        }
    }
}
