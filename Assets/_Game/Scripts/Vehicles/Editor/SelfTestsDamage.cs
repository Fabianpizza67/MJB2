using System.Globalization;
using System.Text;
using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>What a hit does: small bumps nothing at all, a wall at 20, 40, 80 and 120 km/h more and more, with the numbers of the config.</summary>
    public static class SelfTestsDamage
    {
        private const float Dt = 1f / 60f;

        private static VehicleConfig Config => VehicleConfigStore.Current;

        public static void Run()
        {
            Walls();
            SmallBumps();
            Upgrade();
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "damage: " + what);
        }

        private static VehicleEntry Entry(int model)
        {
            return new VehicleEntry { modelIndex = model, saved = new SavedVehicle { id = 1, model = Config.models[model].id, plate = "GN-365-H", ownerAccountId = 5, fuel = 20f } };
        }

        /// <summary>Drives a car into a wall and gives the hits to the service the way the server does (one big hit per 0.35 s).</summary>
        private static VehicleEntry Crash(int model, float kmh, float yaw, out float hardest)
        {
            VehicleSimulator sim = new VehicleSimulator(VehicleConfigStore.Tuning(model, 3), new FlatVehicleWorld { hasWall = true, wallZ = 6f });
            float rad = yaw * Mathf.Deg2Rad;
            VehicleState s = VehicleState.InDrive(Vector3.zero, yaw, new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * (kmh / 3.6f));
            VehicleService service = new VehicleService(null, new SavedVehicles());
            VehicleEntry car = Entry(model);
            hardest = 0f;
            float quiet = 0f;
            for (int i = 0; i < 300; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0f, false, false, GearShift.Neutral));
                hardest = Mathf.Max(hardest, sim.LastImpact * 3.6f);
                quiet -= Dt;
                if (sim.LastImpact * 3.6f >= Config.damage.min_impact_kmh && quiet <= 0f)
                {
                    quiet = 0.35f;
                    service.ApplyHit(car, sim.LastImpact * 3.6f, sim.LastImpactLocal);
                }
            }
            return car;
        }

        private static void Walls()
        {
            StringBuilder table = new StringBuilder("VEHICLE DAMAGE straight into a wall at 10, 20, 40, 80, 120 km/h: front / engine health, parts off");
            float[] speeds = { 10f, 20f, 40f, 80f, 120f };
            for (int m = 0; m < Config.models.Length; m++)
            {
                if (Config.models[m].IsWork)
                {
                    // Heavier than cars, so they lose less in the same crash.
                    continue;
                }
                int[] front = new int[speeds.Length];
                int[] engine = new int[speeds.Length];
                ushort[] off = new ushort[speeds.Length];
                int[] lights = new int[speeds.Length];
                int[] glass = new int[speeds.Length];
                bool asPlanned = true;
                table.Append('\n').Append(Config.models[m].id);
                for (int i = 0; i < speeds.Length; i++)
                {
                    VehicleEntry car = Crash(m, speeds[i], 0f, out float hardest);
                    front[i] = car.saved.damage[VehicleParts.Front];
                    engine[i] = car.saved.damage[VehicleParts.Engine];
                    lights[i] = car.saved.damage[VehicleParts.Lights];
                    glass[i] = car.saved.damage[VehicleParts.Windows];
                    off[i] = car.saved.missingParts;
                    float points = Mathf.Max(0f, speeds[i] - Config.damage.min_impact_kmh) * Config.damage.points_per_kmh;
                    asPlanned &= Mathf.Abs(hardest - speeds[i]) < 2.5f && Mathf.Abs(front[i] - Mathf.Clamp(100f - points, 0f, 100f)) < 4f;
                    table.Append("  ").Append(front[i]).Append(" / ").Append(engine[i]).Append(off[i] != 0 ? " " + VehicleService.PartNames(off[i]) : string.Empty);
                }
                string id = Config.models[m].id;
                Check(asPlanned, id + " loses what the config says at every speed");
                Check(front[0] == 100 && engine[0] == 100 && off[0] == 0 && lights[0] == 100, id + ": 10 km/h does nothing");
                Check(front[1] == 100 && engine[1] == 100 && off[1] == 0 && lights[1] == 100, id + ": 20 km/h does nothing either");
                Check(front[2] >= 60 && front[2] <= 85 && off[2] == 0 && lights[2] < 100 && glass[2] == 100, id + ": 40 km/h is a real crash, nothing falls off (" + front[2] + ")");
                Check(front[3] >= 15 && front[3] <= 45 && engine[3] > 40 && off[3] != 0 && glass[3] < 100, id + ": 80 km/h ruins the front, the car still drives (" + front[3] + ", engine " + engine[3] + ")");
                Check(front[4] == 0 && engine[4] < engine[3], id + ": 120 km/h leaves nothing of the front (engine " + engine[4] + ")");
            }
            Debug.Log(table.ToString());
        }

        private static void SmallBumps()
        {
            int sedan = Config.ModelIndex("lindro_sedan");
            VehicleEntry scraped = Crash(sedan, 60f, 80f, out float side);
            Check(VehicleParts.Missing(scraped.saved.damage) == 0 && scraped.saved.missingParts == 0, "scraping along a wall at 60 km/h does nothing (" + side.ToString("0.0", CultureInfo.InvariantCulture) + " km/h into it)");
            VehicleEntry tapped = Entry(sedan);
            VehicleService service = new VehicleService(null, new SavedVehicles());
            for (int i = 0; i < 50; i++)
            {
                service.ApplyHit(tapped, 24.5f, new Vector2(i % 2 == 0 ? 1f : -1f, 0f));
            }
            Check(VehicleParts.Missing(tapped.saved.damage) == 0 && tapped.saved.missingParts == 0, "fifty light taps leave nothing, not even a loose mirror");
            service.ApplyHit(tapped, 40f, new Vector2(1f, 0f));
            service.ApplyHit(tapped, 40f, new Vector2(1f, 0f));
            Check(VehicleLooseParts.Has(tapped.saved.missingParts, VehicleLooseParts.MirrorRight) && !VehicleLooseParts.Has(tapped.saved.missingParts, VehicleLooseParts.DoorFrontRight),
                "two clear hits of 40 km/h on the side take the mirror, not the door");
        }

        private static void Upgrade()
        {
            VehicleConfig old = VehicleConfig.Parse(VehicleConfigStore.DefaultsJson());
            old.version = 4;
            old.damage.min_impact_kmh = 8f;
            old.damage.points_per_kmh = 2.2f;
            old.damage.pedestrian_hurt_kmh = 12f;
            old.loose_parts.rules[VehicleLooseParts.MirrorLeft].min_hit_kmh = 15f;
            VehicleConfig now = VehicleConfig.Parse(VehicleConfigStore.Upgraded(JsonUtility.ToJson(old)));
            VehicleConfig defaults = VehicleConfig.Parse(VehicleConfigStore.DefaultsJson());
            Check(now.damage.min_impact_kmh == defaults.damage.min_impact_kmh && now.damage.points_per_kmh == defaults.damage.points_per_kmh
                && now.loose_parts.Rule(VehicleLooseParts.MirrorLeft).min_hit_kmh == defaults.loose_parts.Rule(VehicleLooseParts.MirrorLeft).min_hit_kmh,
                "an older config file gets the new thresholds");
            Check(now.damage.pedestrian_hurt_kmh == 12f, "and keeps its own numbers for people who are hit");
            old.version = 6;
            old.damage.min_impact_kmh = 15f;
            old.economy.repair_cents_per_point = 40;
            old.economy.engine_repair_cents = 30000;
            old.economy.fuel_cents_per_litre = 222;
            old.loose_parts.rules[0].repair_cents = 18000;
            now = VehicleConfig.Parse(VehicleConfigStore.Upgraded(JsonUtility.ToJson(old)));
            Check(now.version == VehicleConfig.CurrentVersion && now.economy.repair_cents_per_point == 20 && now.economy.engine_repair_cents == 15000 && now.loose_parts.rules[0].repair_cents == 9000
                && now.damage.min_impact_kmh == defaults.damage.min_impact_kmh && now.economy.fuel_cents_per_litre == 222, "a version 6 file: every repair at half its own price, small bumps for free, the rest kept");
            VehicleConfig again = VehicleConfig.Parse(VehicleConfigStore.Upgraded(JsonUtility.ToJson(now)));
            Check(again.economy.repair_cents_per_point == 20, "a second start does not halve it again");
        }
    }
}
