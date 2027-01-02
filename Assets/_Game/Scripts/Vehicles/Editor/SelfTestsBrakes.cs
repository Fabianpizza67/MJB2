using System.Globalization;
using System.Text;
using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>The brakes: how many metres every model needs at every level, dry and wet, when wheels lock, and that the pedal is gradual.</summary>
    public static class SelfTestsBrakes
    {
        private const float Dt = 1f / 60f;
        private const float From = 100f / 3.6f;

        public static void Run()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            Distances(config);
            Locking(config);
            Pedal(config);
            Upgrade();
        }

        private static VehicleSimulator Sim(int model, int level, float wetness)
        {
            return new VehicleSimulator(VehicleConfigStore.Tuning(model, level), new FlatVehicleWorld()) { Wetness = wetness };
        }

        private static VehicleState Rolling()
        {
            return VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, From));
        }

        /// <summary>Metres to standing still; also the longest time the tyres were sliding and the deepest dip of the nose.</summary>
        private static float Stop(VehicleSimulator sim, float pedal, out float slidSeconds, out float dip)
        {
            VehicleState s = Rolling();
            slidSeconds = 0f;
            dip = 0f;
            for (int i = 0; i < 1500 && s.velocity.sqrMagnitude > 0.0001f; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, pedal, 0f, false));
                slidSeconds += sim.TyreSlip > 0.3f ? Dt : 0f;
                dip = Mathf.Max(dip, s.pitch);
            }
            return s.position.z;
        }

        private static void Distances(VehicleConfig config)
        {
            StringBuilder table = new StringBuilder("VEHICLE BRAKES metres from 100 km/h, dry / wet, level 1 to 5");
            for (int m = 0; m < config.models.Length; m++)
            {
                VehicleModelConfig model = config.models[m];
                if (model.IsWork)
                {
                    // A van and a truck need longer, and a tractor never gets near 100.
                    continue;
                }
                float least = model.Tier == VehicleTier.Super ? 22f : model.Tier == VehicleTier.Police ? 25f : 26f;
                float most = model.Tier == VehicleTier.Super ? 25f : model.Tier == VehicleTier.Police ? 28f : 30f;
                table.Append('\n').Append(model.id);
                bool dryRight = true;
                string wrong = string.Empty;
                bool wetLonger = true;
                for (int level = 1; level <= 5; level++)
                {
                    float dry = Stop(Sim(m, level, 0f), 1f, out _, out _);
                    float wet = Stop(Sim(m, level, 1f), 1f, out _, out _);
                    // Level 5 brakes like a real car, and one without ABS slides a little further still.
                    float longer = level < 4 ? 1f : level == 4 ? 1.06f : 1.21f;
                    bool right = dry >= least * longer * 0.97f && dry <= most * longer * (model.abs || level < 4 ? 1f : 1.13f);
                    dryRight &= right;
                    wrong += right ? string.Empty : " level " + level + ": " + dry.ToString("0.0", CultureInfo.InvariantCulture);
                    wetLonger &= wet > dry * 1.05f;
                    table.Append("  ").Append(dry.ToString("0.0", CultureInfo.InvariantCulture)).Append(" / ").Append(wet.ToString("0.0", CultureInfo.InvariantCulture));
                }
                SelfTests.Check(dryRight, "brakes: " + model.id + " stops from 100 km/h in " + least + "-" + most + " m on dry asphalt at levels 1 to 3, longer at 4 and 5" + wrong);
                SelfTests.Check(wetLonger, "brakes: " + model.id + " needs clearly longer on a wet road at every level");
            }
            Debug.Log(table.ToString());
        }

        private static void Locking(VehicleConfig config)
        {
            int old = config.ModelIndex("zeppa_uno");
            for (int level = 1; level <= 5; level++)
            {
                Stop(Sim(old, level, 0f), 1f, out float stamped, out _);
                Stop(Sim(old, level, 1f), 1f, out float stampedWet, out _);
                Stop(Sim(old, level, 0f), 0.75f, out float gentle, out _);
                bool right = level <= 2 ? stamped == 0f && stampedWet == 0f : level == 3 ? stamped > 0.05f && stamped < 0.5f && stampedWet < 0.6f : stamped > 1f && stampedWet > 1f;
                SelfTests.Check(right, "brakes: level " + level + (level <= 2 ? " never locks the wheels" : level == 3 ? " locks them only for a moment" : " locks them when the pedal is stamped on")
                    + " (" + stamped.ToString("0.00") + " s dry, " + stampedWet.ToString("0.00") + " s wet)");
                SelfTests.Check(gentle == 0f, "brakes: level " + level + " does not lock with the pedal pressed three quarters on a dry road");
            }
            // Steering while braking hard: with ABS the car still turns, with locked wheels it slides on.
            int sedan = config.ModelIndex("lindro_sedan");
            Stop(Sim(sedan, 5, 0f), 1f, out float own, out _);
            SelfTests.Check(own == 0f, "brakes: a car with ABS of its own does not lock its wheels at level 5 (" + own.ToString("0.00") + " s)");
            float withAbs = TurnWhileBraking(Sim(sedan, 5, 0f));
            float locked = TurnWhileBraking(Sim(old, 5, 0f));
            SelfTests.Check(withAbs > locked * 1.3f && withAbs > 4f, "brakes: with ABS the car still steers at full brake (" + withAbs.ToString("0") + " deg, locked " + locked.ToString("0") + " deg)");
        }

        private static float TurnWhileBraking(VehicleSimulator sim)
        {
            VehicleState s = Rolling();
            for (int i = 0; i < 70; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 1f, 0.5f, false));
            }
            return Mathf.Abs(Mathf.DeltaAngle(0f, s.yaw));
        }

        private static void Pedal(VehicleConfig config)
        {
            int sedan = config.ModelIndex("lindro_sedan");
            for (int level = 1; level <= 5; level += 2)
            {
                float half = Stop(Sim(sedan, level, 0f), 0.5f, out _, out float halfDip);
                float quarter = Stop(Sim(sedan, level, 0f), 0.25f, out _, out _);
                float full = Stop(Sim(sedan, level, 0f), 1f, out _, out float dip);
                SelfTests.Check(half > full * 1.35f && quarter > half * 1.5f, "brakes: the pedal is gradual at level " + level + " (" + full.ToString("0") + " m full, " + half.ToString("0") + " m half, "
                    + quarter.ToString("0") + " m a quarter)");
                SelfTests.Check(dip > 0.4f && dip < 3f && halfDip < dip, "brakes: the nose dips gently at level " + level + " (" + dip.ToString("0.0") + " deg)");
            }
        }

        private static void Upgrade()
        {
            VehicleConfig old = VehicleConfig.Parse(VehicleConfigStore.DefaultsJson());
            old.version = 4;
            old.economy.fuel_cents_per_litre = 222;
            old.models[0].stop_from_100_m = 90f;
            old.handling_levels[3].abs = true;
            VehicleConfig now = VehicleConfig.Parse(VehicleConfigStore.Upgraded(JsonUtility.ToJson(old)));
            SelfTests.Check(now.version == VehicleConfig.CurrentVersion && now.economy.fuel_cents_per_litre == 222 && now.models[0].stop_from_100_m < 35f && !now.handling_levels[3].abs,
                "brakes: a version 4 config file gets the new brakes and keeps its prices");
        }
    }
}
