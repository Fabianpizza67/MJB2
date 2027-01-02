using System.Globalization;
using System.Text;
using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// The measured tests of the realistic driving: pulling away in every gear with every vehicle, metres to a stop on a dry, wet and worn
    /// set, how fast everything is against how fast it was before the engines got a torque curve, sliding and catching it, the driving aids,
    /// and the same with a slow connection. The tables go to the log.
    /// </summary>
    public static partial class SelfTestsRealism
    {
        private const float Dt = 1f / 60f;
        private const float Stalled = -1f;

        private static VehicleConfig config;

        /// <summary>Seconds to 50, 80 and 100 km/h and the top speed at level 3, measured before build 35 (0: never gets there).</summary>
        private static readonly (string id, float to50, float to80, float to100, float top)[] Before =
        {
            ("zeppa_uno", 3.6f, 6.7f, 9.8f, 156.5f), ("orvik_e", 3.4f, 6.5f, 9.7f, 137.7f), ("lindro_familia", 3.3f, 5.8f, 8.2f, 181.8f), ("lindro_sedan", 3.1f, 5.6f, 7.6f, 201.3f),
            ("corvane_eq", 1.3f, 2.4f, 3.4f, 228.2f), ("astrel_terra", 1.5f, 3.4f, 5.0f, 216.9f), ("velcore_fulmine", 1.7f, 2.9f, 3.7f, 248.4f), ("politie", 1.4f, 2.6f, 3.5f, 242.5f),
            ("corvane_halden", 1.4f, 3.1f, 4.6f, 222.8f), ("akkra_tractor", 0f, 0f, 0f, 39.5f), ("lindro_vrachter", 3.9f, 7.6f, 11.4f, 136.7f), ("astrel_kolos", 4.4f, 9.9f, 0f, 83.9f),
            ("ambulance", 3.6f, 6.5f, 9.5f, 161.4f), ("astrel_titan", 4.3f, 9.2f, 0f, 83.9f), ("yard_lifter", 0f, 0f, 0f, 19.6f)
        };

        public static void Run()
        {
            config = VehicleConfigStore.Current;
            PullAway();
            TooHighRolling();
            Engines();
            Stopping();
            Speeds();
            Catching();
            Aids();
            TyreWear();
            Connection();
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "realism: " + what);
        }

        private static string F(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static VehicleSimulator Sim(string model, int level, float wet = 0f)
        {
            return new VehicleSimulator(VehicleConfigStore.Tuning(config.ModelIndex(model), level), new FlatVehicleWorld()) { Wetness = wet };
        }

        // ---------------------------------------------------------------- gears

        /// <summary>From standing still in this gear with the clutch let up in so many seconds: km/h four seconds later, or <see cref="Stalled"/>.</summary>
        private static float Off(string id, int gear, float seconds, float throttle, GearMode mode = GearMode.Manual)
        {
            VehicleSimulator sim = Sim(id, 3);
            VehicleState s = new VehicleState(Vector3.zero, 0f);
            s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, true, false, (GearShift)((int)GearShift.Gear1 + gear - 1), mode, 1f));
            for (float t = 0f; t < 1.2f; t += Dt)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, mode == GearMode.Manual ? throttle : 0f, 0f, 0f, true, false, GearShift.None, mode, 1f));
            }
            float pedal = 1f;
            for (float t = 0f; t < seconds + 4f; t += Dt)
            {
                pedal = Mathf.MoveTowards(pedal, 0f, Dt / seconds);
                s = sim.Step(s, new VehicleCommand(0, Dt, throttle, 0f, 0f, false, false, GearShift.None, mode, mode == GearMode.Manual ? pedal : 0f));
                if (s.stalled)
                {
                    return Stalled;
                }
            }
            return s.ForwardSpeed * 3.6f;
        }

        private static string Say(float kmh)
        {
            return kmh == Stalled ? " stalls" : F(kmh).PadLeft(7);
        }

        private static void PullAway()
        {
            StringBuilder table = new StringBuilder("REALISM pulling away, level 3, km/h four seconds after the clutch is up\nvehicle          gear  dropped, no gas  quick, half  careful, half  quick, full  slow, full  very slow, full  assisted, full");
            for (int m = 0; m < config.models.Length; m++)
            {
                VehicleModelConfig model = config.models[m];
                if (model.IsTrailer || model.Energy == EnergyKind.Electric || model.gears < 2)
                {
                    continue;
                }
                float firstAssisted = 0f;
                bool weaker = true;
                float lastCareful = float.MaxValue;
                for (int gear = 1; gear <= model.gears; gear++)
                {
                    float dropped = Off(model.id, gear, 0.25f, 0f);
                    float quick = Off(model.id, gear, 0.25f, 0.5f);
                    float careful = Off(model.id, gear, 1.5f, 0.5f);
                    float stamped = Off(model.id, gear, 0.25f, 1f);
                    float slow = Off(model.id, gear, 2.5f, 1f);
                    float slowest = Off(model.id, gear, 5f, 1f);
                    float assisted = Off(model.id, gear, 0.1f, 1f, GearMode.Sequential);
                    table.Append('\n').Append(model.id.PadRight(17)).Append(gear).Append("    ").Append(Say(dropped)).Append("          ").Append(Say(quick)).Append("      ").Append(Say(careful)).Append("        ")
                        .Append(Say(stamped)).Append("      ").Append(Say(slow)).Append("     ").Append(Say(slowest)).Append("          ").Append(Say(assisted));
                    string where = model.id + " gear " + gear;
                    if (gear == 1)
                    {
                        firstAssisted = assisted;
                        Check(quick > 0f && careful > 0f && stamped > 0f, where + " pulls away with half and with full throttle");
                    }
                    if (gear == 2)
                    {
                        // A tractor is so slow in second that its idling engine just gets it going.
                        Check((dropped == Stalled || model.kind == "tractor") && slow > 0f && stamped > 0f, where + ": without throttle it stalls, with throttle and care it goes (" + Say(slow) + " km/h)");
                    }
                    if (gear == 3)
                    {
                        // A tractor and a truck have their gears close together, so their third is like the second of a car.
                        Check(dropped == Stalled && (model.IsWork && model.kind != "van" || quick == Stalled), where + " is hard: half throttle and a quick foot stall it");
                    }
                    if (gear >= 6 || gear == model.gears)
                    {
                        Check(dropped == Stalled && quick == Stalled && careful == Stalled && stamped == Stalled && slow == Stalled && slowest == Stalled,
                            where + " always stalls, whatever the throttle does (" + Say(stamped) + Say(slow) + Say(slowest) + ")");
                        Check(assisted != Stalled && assisted < firstAssisted * 0.35f, where + ": assisted shifting never stalls but only crawls (" + Say(assisted) + " against " + Say(firstAssisted) + " in first)");
                    }
                    weaker &= careful <= lastCareful || gear <= 3;
                    lastCareful = careful;
                }
                Check(weaker, model.id + ": a higher gear never pulls away easier");
            }
            Debug.Log(table.ToString());
        }

        /// <summary>Rolling at a walking or town speed in the highest gear: full throttle gives little and the engine struggles; in the right gear it does not.</summary>
        private static void TooHighRolling()
        {
            for (int m = 0; m < config.models.Length; m++)
            {
                VehicleModelConfig model = config.models[m];
                if (model.IsTrailer || model.Energy == EnergyKind.Electric || model.gears < 5)
                {
                    continue;
                }
                VehicleTuning t = VehicleConfigStore.Tuning(m, 3);
                // So fast that the engine turns just above idle in the highest gear.
                float speed = t.idleRpm * 1.05f / t.Rpm(1f, t.gears);
                int right = 1;
                while (right < t.gears && t.Rpm(speed, right + 1) > t.redlineRpm * 0.45f)
                {
                    right++;
                }
                // A tractor is light for what its engine can do: it struggles, and still gets there.
                float high = Gain(model.id, speed, t.gears, out float shakesHigh);
                float low = Gain(model.id, speed, right, out float shakesLow);
                Check(shakesHigh > 0.6f && shakesLow < 0.05f && high < low * (model.kind == "tractor" ? 0.95f : t.engine == TorqueKind.Diesel ? 0.5f : 0.3f), model.id + " at " + F(speed * 3.6f) + " km/h in gear " + t.gears + " struggles and shakes (+" + F(high) + " km/h in 1 s, shaking "
                    + F(shakesHigh) + "), in gear " + right + " it pulls (+" + F(low) + ", " + F(shakesLow) + ")");
            }
        }

        private static float Gain(string id, float speed, int gear, out float shakes)
        {
            VehicleSimulator sim = Sim(id, 3);
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, speed));
            s.byHand = true;
            s.gear = (sbyte)gear;
            s.rpm = sim.Tuning.Rpm(speed, gear);
            shakes = 0f;
            for (int i = 0; i < 60; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 1f, 0f, 0f, false, false, GearShift.None, GearMode.Manual, 0f));
                if (i == 3)
                {
                    shakes = VehicleSimulator.Struggles(sim.Tuning, s.rpm);
                }
            }
            return (s.ForwardSpeed - speed) * 3.6f;
        }

        private static void Engines()
        {
            foreach (TorqueKind kind in new[] { TorqueKind.Petrol, TorqueKind.Sport, TorqueKind.Diesel })
            {
                float best = 0f;
                float bestAt = 0f;
                float power = 0f;
                for (int i = 0; i <= 100; i++)
                {
                    float torque = EngineCurve.Torque(kind, i * 0.01f);
                    bestAt = torque > best ? i * 0.01f : bestAt;
                    best = Mathf.Max(best, torque);
                    power = Mathf.Max(power, torque * EngineCurve.Best(kind, 100000f, 6000f) * i * 0.01f * 6000f * 2f * Mathf.PI / 60f);
                }
                Check(Mathf.Abs(best - 1f) < 0.001f && Mathf.Abs(power - 100000f) < 500f && EngineCurve.Torque(kind, 0.1f) < 0.45f,
                    kind + " engine: best torque at " + Mathf.RoundToInt(bestAt * 100f) + " % of the redline, weak near idle, and its power is what the file says (" + Mathf.RoundToInt(power) + " W of 100000)");
            }
            Check(EngineCurve.Torque(TorqueKind.Diesel, 0.3f) > EngineCurve.Torque(TorqueKind.Petrol, 0.3f) && EngineCurve.Torque(TorqueKind.Petrol, 0.3f) > EngineCurve.Torque(TorqueKind.Sport, 0.3f),
                "low down a diesel is the strongest and a sports engine the weakest");
        }

        // ---------------------------------------------------------------- speed and brakes

        private static void Speeds()
        {
            StringBuilder table = new StringBuilder("REALISM seconds to 50 / 80 / 100 km/h and top speed, level 3, before -> now");
            foreach ((string id, float to50, float to80, float to100, float top) in Before)
            {
                VehicleSimulator sim = Sim(id, 3);
                VehicleState s = VehicleState.InDrive(Vector3.zero, 0f);
                float a = 0f;
                float b = 0f;
                float c = 0f;
                for (float t = Dt; t < 90f; t += Dt)
                {
                    s = sim.Step(s, new VehicleCommand(0, Dt, 1f, 0f, 0f, false));
                    float kmh = s.ForwardSpeed * 3.6f;
                    a = a == 0f && kmh >= 50f ? t : a;
                    b = b == 0f && kmh >= 80f ? t : b;
                    c = c == 0f && kmh >= 100f ? t : c;
                }
                float now = s.ForwardSpeed * 3.6f;
                table.Append('\n').Append(id.PadRight(17)).Append(F(to50)).Append(" -> ").Append(F(a)).Append("   ").Append(F(to80)).Append(" -> ").Append(F(b)).Append("   ").Append(F(to100)).Append(" -> ").Append(F(c))
                    .Append("   ").Append(F(top)).Append(" -> ").Append(F(now)).Append(" km/h");
                float was = to100 > 0f ? to100 : to80;
                float takes = to100 > 0f ? c : b;
                Check(Mathf.Abs(now - top) < 2f && (was == 0f || takes > was * 0.8f && takes < was * 1.2f), id + " is about as fast as it was (" + F(was) + " -> " + F(takes) + " s, top " + F(top) + " -> " + F(now) + ")");
            }
            Debug.Log(table.ToString());
        }

        private static float Stop(string id, int level, float wet, float worn, out bool straight)
        {
            VehicleSimulator sim = Sim(id, level, wet);
            sim.Condition = new VehicleCondition { power = 1f, topSpeed = 1f, wornFront = worn, wornRear = worn };
            float from = Mathf.Min(100f, config.Model(config.ModelIndex(id)).top_speed_kmh) / 3.6f;
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, from));
            for (int i = 0; i < 3000 && s.velocity.sqrMagnitude > 0.0001f; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 1f, 0f, false));
            }
            straight = Mathf.Abs(s.position.x) < 0.5f && Mathf.Abs(Mathf.DeltaAngle(0f, s.yaw)) < 3f;
            return s.position.z;
        }

        private static void Stopping()
        {
            StringBuilder table = new StringBuilder("REALISM metres from 100 km/h (or the top speed) to a stop: dry, wet, worn out dry, worn out wet\nvehicle          level 3                    level 5");
            for (int m = 0; m < config.models.Length; m++)
            {
                if (config.models[m].IsTrailer)
                {
                    continue;
                }
                string id = config.models[m].id;
                table.Append('\n').Append(id.PadRight(17));
                for (int level = 3; level <= 5; level += 2)
                {
                    float dry = Stop(id, level, 0f, 0f, out bool a);
                    float wet = Stop(id, level, 1f, 0f, out bool b);
                    float wornDry = Stop(id, level, 0f, 1f, out bool c);
                    float wornWet = Stop(id, level, 1f, 1f, out bool d);
                    float half = Stop(id, level, 0f, 0.5f, out _);
                    table.Append(F(dry)).Append("  ").Append(F(wet)).Append("  ").Append(F(wornDry)).Append("  ").Append(F(wornWet)).Append("      ");
                    Check(a && b && c && d, id + " level " + level + " stays straight while braking hard");
                    Check(wet > dry * 1.15f && wornDry > dry * 1.08f && wornWet > wet * 1.3f && half < dry * 1.09f,
                        id + " level " + level + ": wet is longer, worn tyres too and above all in the wet, half worn hardly (" + F(dry) + ", " + F(wet) + ", " + F(wornDry) + ", " + F(wornWet) + ", half worn " + F(half) + ")");
                }
            }
            Debug.Log(table.ToString());
        }
    }
}
