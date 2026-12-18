using System.Collections.Generic;
using System.Runtime.InteropServices;
using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// How the cars feel, as numbers: the tyre curve, stability at top speed, full keyboard steering at speed, a small movement of a
    /// steering wheel, lifting off and braking in a corner, one wheel off the road, downforce, the steering help per level and the
    /// force that goes back to a wheel. Logs the figures a tuner wants to compare.
    /// </summary>
    public static class SelfTestsHandling
    {
        private const float Dt = 1f / 60f;

        private struct Trip
        {
            public VehicleState state;
            public float mostSlide;
            public float mostYaw;
            public bool finite;
        }

        public static void Run()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            Curve();
            ConfigUpgrade();
            HighSpeed(config);
            FullKeySteering(config);
            WheelSteering(config);
            LiftAndBrake(config);
            MixedSurface(config);
            Downforce(config);
            SteeringHelp(config);
            ReverseWithPedals(config);
            WheelForce(config);
            ForceModel();
#if UNITY_EDITOR_WIN
            DirectInputLayout();
#endif
        }

        private static VehicleSimulator Sim(int model, int level, float wetness = 0f)
        {
            return new VehicleSimulator(VehicleConfigStore.Tuning(model, level), new FlatVehicleWorld()) { Wetness = wetness, Detailed = true };
        }

        private static Trip At(float kmh)
        {
            return new Trip { state = new VehicleState(Vector3.zero, 0f) { velocity = new Vector2(0f, kmh / 3.6f) }, finite = true };
        }

        private static float Slide(in VehicleState s)
        {
            if (s.velocity.sqrMagnitude < 4f)
            {
                return 0f;
            }
            float yaw = s.yaw * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
            return Mathf.Atan2(Vector2.Dot(s.velocity, new Vector2(fwd.y, -fwd.x)), Vector2.Dot(s.velocity, fwd)) * Mathf.Rad2Deg;
        }

        private static void Drive(VehicleSimulator sim, ref Trip r, float seconds, float throttle, float brake, float steer, bool direct = false)
        {
            int frames = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < frames; i++)
            {
                r.state = sim.Step(r.state, new VehicleCommand(0, Dt, throttle, brake, steer, false, direct));
                r.mostSlide = Mathf.Max(r.mostSlide, Mathf.Abs(Slide(r.state)));
                r.mostYaw = Mathf.Max(r.mostYaw, Mathf.Abs(r.state.yawRate));
                r.finite &= r.state.IsFinite() && sim.Recoveries == 0;
            }
        }

        private static float SideG(in VehicleState s)
        {
            return s.yawRate * s.velocity.magnitude / VehicleTuning.Gravity;
        }

        private static void Curve()
        {
            bool smooth = true;
            foreach (float slide in new[] { 0.8f, 0.92f })
            {
                float before = 0f;
                for (int i = 1; i <= 1000; i++)
                {
                    float slip = i * 0.01f;
                    float v = VehicleSimulator.Curve(slip, slide);
                    smooth &= Mathf.Abs(v - before) < 0.0155f && (slip <= 1f ? v > before : v <= before + 1e-5f) && v <= 1.0001f;
                    before = v;
                }
                smooth &= before > slide && before < slide + 0.02f;
            }
            SelfTests.Check(smooth, "handling: the tyre grip rises to a peak and then falls off gently, without a step");
        }

        private static void ConfigUpgrade()
        {
            VehicleConfig old = VehicleConfig.Parse(VehicleConfigStore.DefaultsJson());
            old.version = 1;
            old.economy.fuel_cents_per_litre = 123;
            old.models[0].mass_kg = 1111f;
            old.handling_levels[0].grip = 0.5f;
            old.models[old.ModelIndex("velcore_fulmine")].downforce_area = 0f;
            VehicleConfig now = VehicleConfig.Parse(VehicleConfigStore.Upgraded(JsonUtility.ToJson(old)));
            SelfTests.Check(now.version == VehicleConfig.CurrentVersion && now.economy.fuel_cents_per_litre == 123 && Mathf.Approximately(now.models[0].mass_kg, 1111f)
                && now.handling_levels[0].grip > 1f && now.models[now.ModelIndex("velcore_fulmine")].downforce_area > 0.5f,
                "handling: an older config file gets the new handling numbers and keeps its prices and models");
            string current = VehicleConfigStore.DefaultsJson();
            SelfTests.Check(VehicleConfigStore.Upgraded(current) == current && VehicleConfigStore.Upgraded("{broken") == "{broken", "handling: an up to date file is used as it is");
        }

        private static void HighSpeed(VehicleConfig config)
        {
            int model = config.ModelIndex("velcore_fulmine");
            for (int level = 1; level <= 5; level++)
            {
                VehicleSimulator sim = Sim(model, level);
                Trip r = At(248f);
                // Small corrections of a hand on a wheel (10 degrees of a 900 degree wheel) for ten seconds, then hands still.
                for (int i = 0; i < 10; i++)
                {
                    Drive(sim, ref r, 0.5f, 1f, 0f, i % 2 == 0 ? 0.022f : -0.022f, true);
                }
                Drive(sim, ref r, 2f, 1f, 0f, 0f, true);
                SelfTests.Check(r.finite && r.mostSlide < 2.5f && Mathf.Abs(r.state.yawRate) < 0.005f,
                    "handling: level " + level + " supercar is calm at 248 km/h with small corrections (slide " + r.mostSlide.ToString("0.0") + " deg)");
                Trip lane = At(248f);
                Drive(sim, ref lane, 0.4f, 0.8f, 0f, 0.5f);
                Drive(sim, ref lane, 0.5f, 0.8f, 0f, -0.5f);
                Drive(sim, ref lane, 2f, 0.8f, 0f, 0f);
                SelfTests.Check(lane.finite && lane.mostSlide < 10f && Mathf.Abs(lane.state.yawRate) < 0.03f,
                    "handling: level " + level + " supercar changes lanes at 248 km/h with half steering and settles (slide " + lane.mostSlide.ToString("0.0") + " deg)");
                Trip stop = At(248f);
                Drive(sim, ref stop, 12f, 0f, 1f, 0f);
                SelfTests.Check(stop.finite && Mathf.Abs(stop.state.yaw > 180f ? stop.state.yaw - 360f : stop.state.yaw) < 1f && stop.state.position.z < 420f,
                    "handling: level " + level + " supercar brakes straight from 248 km/h in " + stop.state.position.z.ToString("0") + " m");
            }
        }

        private static void FullKeySteering(VehicleConfig config)
        {
            for (int m = 0; m < config.models.Length; m++)
            {
                for (int level = 1; level <= 5; level++)
                {
                    VehicleSimulator sim = Sim(m, level);
                    float worst = 0f;
                    float grip = 10f;
                    bool finite = true;
                    foreach (float kmh in new[] { 60f, 100f, 140f, 200f, 240f })
                    {
                        if (kmh / 3.6f > sim.Tuning.topSpeed)
                        {
                            continue;
                        }
                        Trip r = At(kmh);
                        Drive(sim, ref r, 2f, 0.35f, 0f, 1f);
                        worst = Mathf.Max(worst, r.mostSlide);
                        finite &= r.finite;
                        grip = Mathf.Min(grip, Mathf.Abs(r.mostYaw) * r.state.velocity.magnitude / VehicleTuning.Gravity);
                        Drive(sim, ref r, 2f, 0.2f, 0f, 0f);
                        finite &= r.finite && Mathf.Abs(r.state.yawRate) < 0.05f;
                    }
                    SelfTests.Check(finite && worst < (level <= 3 ? 10f : 14f) && grip > 0.5f, "handling: " + config.models[m].id + " level " + level
                        + ", full steering keys from 60 to 240 km/h never spin it and it straightens out (slide " + worst.ToString("0.0") + " deg)");
                }
            }
            VehicleSimulator slalom = Sim(config.ModelIndex("velcore_fulmine"), 3);
            foreach (float kmh in new[] { 60f, 100f, 150f, 240f })
            {
                Trip r = At(kmh);
                for (int i = 0; i < 4; i++)
                {
                    Drive(slalom, ref r, 0.8f, 0.4f, 0f, i % 2 == 0 ? 1f : -1f);
                }
                Drive(slalom, ref r, 2f, 0.2f, 0f, 0f);
                SelfTests.Check(r.finite && r.mostSlide < 25f && Mathf.Abs(r.state.yawRate) < 0.05f,
                    "handling: level 3 supercar survives a slalom with full keys at " + kmh + " km/h (slide " + r.mostSlide.ToString("0.0") + " deg)");
            }
        }

        /// <summary>The same small movement of a real wheel gives a proportional turn, at once and without the keyboard's limits.</summary>
        private static void WheelSteering(VehicleConfig config)
        {
            int model = config.ModelIndex("lindro_sedan");
            VehicleSimulator sim = Sim(model, 3);
            Trip r = At(0f);
            Drive(sim, ref r, Dt * 3f, 0f, 0f, 0.3f, true);
            SelfTests.Check(Mathf.Abs(r.state.steer - 0.3f) < 0.001f, "handling: the front wheels are where the steering wheel is after 50 ms (" + r.state.steer.ToString("0.000") + ")");
            r = At(100f);
            Drive(sim, ref r, 1f, 0.3f, 0f, 0.3f, true);
            SelfTests.Check(Mathf.Abs(r.state.steer - 0.3f) < 0.03f, "handling: also at 100 km/h the angle stays the driver's (" + r.state.steer.ToString("0.000") + ")");
            string log = string.Empty;
            foreach (float kmh in new[] { 50f, 100f, 180f })
            {
                Trip small = At(kmh);
                Drive(sim, ref small, 1.5f, 0.3f, 0f, 0.02f, true);
                Trip twice = At(kmh);
                Drive(sim, ref twice, 1.5f, 0.3f, 0f, 0.04f, true);
                float ratio = SideG(twice.state) / SideG(small.state);
                log += " " + kmh + " km/h " + SideG(small.state).ToString("0.000") + " g;";
                SelfTests.Check(ratio > 1.7f && ratio < 2.1f, "handling: twice the wheel angle is twice the corner at " + kmh + " km/h (" + ratio.ToString("0.00") + "x)");
            }
            Debug.Log("VEHICLE PHYSICS 9 degrees of a 900 degree wheel, lindro_sedan level 3:" + log);
        }

        private static void LiftAndBrake(VehicleConfig config)
        {
            foreach (string id in new[] { "lindro_sedan", "velcore_fulmine" })
            {
                int model = config.ModelIndex(id);
                for (int level = 1; level <= 5; level++)
                {
                    VehicleSimulator sim = Sim(model, level);
                    Trip lift = At(90f);
                    Drive(sim, ref lift, 2f, 0.3f, 0f, 0.6f);
                    Drive(sim, ref lift, 1.5f, 0f, 0f, 0.6f);
                    Trip brake = At(90f);
                    Drive(sim, ref brake, 1.5f, 0.3f, 0f, 0.6f);
                    float before = brake.state.velocity.magnitude;
                    Drive(sim, ref brake, 1f, 0f, 0.6f, 0.6f);
                    float slowed = (before - brake.state.velocity.magnitude) / VehicleTuning.Gravity;
                    SelfTests.Check(lift.finite && lift.mostSlide < 12f, "handling: " + id + " level " + level + " does not snap when the throttle is lifted in a corner at 90 km/h ("
                        + lift.mostSlide.ToString("0.0") + " deg)");
                    SelfTests.Check(brake.finite && brake.mostSlide < (level <= 3 ? 14f : 18f) && slowed > 0.25f, "handling: " + id + " level " + level + " brakes in a corner without spinning ("
                        + brake.mostSlide.ToString("0.0") + " deg, " + slowed.ToString("0.00") + " g)");
                }
            }
        }

        /// <summary>Right wheels on the grass: less grip than on the road, more than with all four in it.</summary>
        private static void MixedSurface(VehicleConfig config)
        {
            int model = config.ModelIndex("lindro_sedan");
            float road = Stop(model, new FlatVehicleWorld());
            float grass = Stop(model, new FlatVehicleWorld { surface = config.SurfaceIndex("grass") });
            float half = Stop(model, new HalfGrassWorld { grass = config.SurfaceIndex("grass") });
            SelfTests.Check(half > road * 1.1f && half < grass * 0.9f, "handling: two wheels on the grass brake between road and grass (" + road.ToString("0") + ", " + half.ToString("0") + ", "
                + grass.ToString("0") + " m)");
        }

        private static float Stop(int model, IVehicleWorld world)
        {
            VehicleSimulator sim = new VehicleSimulator(VehicleConfigStore.Tuning(model, 3), world);
            Trip r = At(100f);
            Drive(sim, ref r, 10f, 0f, 1f, 0f);
            return r.state.position.z;
        }

        private sealed class HalfGrassWorld : IVehicleWorld
        {
            private readonly FlatVehicleWorld flat = new FlatVehicleWorld();
            public int grass;

            public bool ProbeGround(Vector3 from, float length, out float distance, out Vector3 normal, out int surface)
            {
                bool hit = flat.ProbeGround(from, length, out distance, out normal, out surface);
                surface = from.x > 0f ? grass : 0;
                return hit;
            }

            public int Overlap(Vector3 centre, Quaternion rotation, Vector3 half, VehicleContact[] results)
            {
                return 0;
            }
        }

        private static void Downforce(VehicleConfig config)
        {
            VehicleSimulator sim = Sim(config.ModelIndex("velcore_fulmine"), 3);
            Trip r = At(240f);
            Drive(sim, ref r, 0.1f, 0.5f, 0f, 0f);
            float load = sim.TyreLoad[0] + sim.TyreLoad[1] + sim.TyreLoad[2] + sim.TyreLoad[3];
            float weight = sim.Tuning.mass * VehicleTuning.Gravity;
            SelfTests.Check(load > weight * 1.15f && load < weight * 1.4f, "handling: at 240 km/h the air presses the supercar down with " + ((load / weight - 1f) * 100f).ToString("0") + " % of its weight");
            r = At(60f);
            Drive(sim, ref r, 1.5f, 0.3f, 0f, 0.8f);
            SelfTests.Check(sim.TyreLoad[0] > sim.TyreLoad[1] * 1.2f && sim.TyreLoad[2] > sim.TyreLoad[3] * 1.2f, "handling: in a right-hand corner the left tyres carry more");
            r = At(100f);
            Drive(sim, ref r, 0.5f, 0f, 0.6f, 0f);
            SelfTests.Check(sim.TyreLoad[0] > weight * 0.28f, "handling: braking puts weight on the front tyres");
        }

        /// <summary>A sliding car with the wheel held straight: the help turns the front wheels into the slide, less per level, none at 5.</summary>
        private static void SteeringHelp(VehicleConfig config)
        {
            int model = config.ModelIndex("lindro_sedan");
            float before = 100f;
            string log = string.Empty;
            bool less = true;
            for (int level = 1; level <= 5; level++)
            {
                VehicleSimulator sim = Sim(model, level);
                VehicleState s = new VehicleState(Vector3.zero, 15f) { velocity = new Vector2(0f, 80f / 3.6f) };
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, true));
                float help = -s.steer * sim.Tuning.maxSteer * Mathf.Rad2Deg;
                less &= help < before;
                before = help;
                log += " " + help.ToString("0.0");
                if (level == 5)
                {
                    SelfTests.Check(Mathf.Abs(help) < 0.01f, "handling: no steering help at level 5");
                }
            }
            SelfTests.Check(less, "handling: the help with steering into a slide of 15 deg gets smaller every level (deg:" + log + ")");
        }

        /// <summary>Direction and size of what goes to a wheel. What the wheel does with it is UNVERIFIED.</summary>
        private static void ForceModel()
        {
            WheelForceStrengths full = new WheelForceStrengths { overall = 1f, spring = 1f, tyres = 1f, road = 1f };
            WheelForceSituation s = new WheelForceSituation { speed = 25f, align = -0.4f, frontSlip = 0.5f, roughness = 0.02f, wheelAngle = 60f, lockAngle = 450f };
            WheelForces corner = WheelForceModel.Compute(s, full);
            s.align = -0.15f;
            s.frontSlip = 2f;
            WheelForces sliding = WheelForceModel.Compute(s, full);
            SelfTests.Check(corner.push < -0.3f && sliding.spring < corner.spring * 0.4f && sliding.push > corner.push, "force: pulls back in a right-hand corner and goes light when the front slides");
            s = new WheelForceSituation { speed = 0f, wheelAngle = 20f, lockAngle = 450f };
            SelfTests.Check(WheelForceModel.Compute(s, full).spring < corner.spring * 0.3f, "force: the spring is weak in a standing car");
            s = new WheelForceSituation { wheelAngle = 280f, lockAngle = 270f };
            float right = WheelForceModel.Compute(s, full).push;
            s.wheelAngle = -300f;
            SelfTests.Check(right < -0.5f && WheelForceModel.Compute(s, full).push > 0.95f, "force: past the car's own range the wheel is pushed back (soft lock)");
            s = new WheelForceSituation { speed = 20f, align = -1.5f, roughness = 1f, knock = 1f, lockAngle = 450f };
            WheelForces off = WheelForceModel.Compute(s, new WheelForceStrengths { spring = 1f, tyres = 1f, road = 1f });
            WheelForces most = WheelForceModel.Compute(s, full);
            SelfTests.Check(off.push == 0f && off.spring == 0f && off.vibration == 0f && off.damper == 0f && Mathf.Abs(most.push) <= 1f && most.vibration <= 1f && most.spring <= 1f,
                "force: strength 0 gives nothing, and nothing is ever above 100 %");
            SelfTests.Check(WheelForceModel.Kerb(0.12f, 0.2f) > 0.5f && WheelForceModel.Kerb(0.02f, 0.3f) == 0f && WheelForceModel.Roughness("cobbles") > WheelForceModel.Roughness("asphalt") * 5f,
                "force: a kerb knocks, a slope does not, cobbles are rougher than asphalt");
        }

#if UNITY_EDITOR_WIN
        /// <summary>The memory layout DirectInput expects on 64 bit Windows, and that it starts and lists devices. Sends no force to anything.</summary>
        private static void DirectInputLayout()
        {
            SelfTests.Check(Marshal.SizeOf<DirectInputApi.Effect>() == 80 && Marshal.SizeOf<DirectInputApi.DataFormat>() == 32 && Marshal.SizeOf<DirectInputApi.ObjectFormat>() == 24
                && Marshal.SizeOf<DirectInputApi.DeviceInstance>() == 1100 && Marshal.SizeOf<DirectInputApi.PropertyNumber>() == 20, "force: DirectInput's structures have the size Windows expects");
            List<string> names = new List<string>();
            int result = DirectInputForce.List(names);
            SelfTests.Check(result >= 0, "force: DirectInput starts and lists force feedback devices (" + names.Count + " now, result " + result.ToString("X8") + ")");
            // A wheel that does not exist: the thread must end by itself with a reason.
            using (DirectInputForce none = new DirectInputForce(0x1234, 0x4321, System.IntPtr.Zero))
            {
                for (int i = 0; i < 100 && none.State == "starting"; i++)
                {
                    System.Threading.Thread.Sleep(50);
                }
                SelfTests.Check(!none.Available && none.State.Contains("no force feedback for this wheel"), "force: an unknown wheel ends in a clear reason (" + none.State + ")");
            }
        }
#endif

        private static void ReverseWithPedals(VehicleConfig config)
        {
            VehicleSimulator sim = Sim(config.ModelIndex("lindro_sedan"), 3);
            Trip r = At(30f);
            Drive(sim, ref r, 5f, 0f, 1f, 0f, true);
            SelfTests.Check(r.state.gear > 0 && r.state.velocity.sqrMagnitude < 0.0001f, "handling: holding the brake pedal stops the car and does not drive it backwards");
            Drive(sim, ref r, 0.2f, 0f, 0f, 0f, true);
            Drive(sim, ref r, 2f, 0f, 1f, 0f, true);
            SelfTests.Check(r.state.gear < 0 && r.state.ForwardSpeed < -1f, "handling: letting go and pressing again selects reverse");
        }

        private static void WheelForce(VehicleConfig config)
        {
            int model = config.ModelIndex("lindro_sedan");
            VehicleSimulator sim = Sim(model, 5);
            Trip r = At(80f);
            Drive(sim, ref r, 1f, 0.3f, 0f, 0.06f, true);
            float gentle = sim.AlignTorque;
            r = At(80f);
            float most = 0f;
            for (int i = 0; i < 60; i++)
            {
                Drive(sim, ref r, Dt, 0.3f, 0f, i / 60f * 0.25f, true);
                most = Mathf.Min(most, sim.AlignTorque);
            }
            Drive(sim, ref r, 1f, 0.3f, 0f, 1f, true);
            float sliding = sim.AlignTorque;
            SelfTests.Check(gentle < -0.05f && most < gentle && sliding < 0f && sliding > most * 0.6f, "handling: the force on the steering wheel pulls back to straight, grows with the corner ("
                + gentle.ToString("0.00") + ", " + most.ToString("0.00") + ") and goes light when the front slides (" + sliding.ToString("0.00") + ")");
        }
    }
}
