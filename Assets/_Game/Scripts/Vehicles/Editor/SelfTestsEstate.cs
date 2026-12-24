using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Vehicles.Screens;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>The ninth model (the Corvane Halden), boots and prices, and a kept config file that does not know the newest models.</summary>
    public static class SelfTestsEstate
    {
        private const string Estate = "corvane_halden";

        public static void Run()
        {
            VehicleConfig config = VehicleConfig.Parse(VehicleConfigStore.DefaultsJson());
            Best(config);
            KeptFile(config);
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, what);
        }

        private static void Best(VehicleConfig config)
        {
            int index = config.ModelIndex(Estate);
            Check(index == 8 && config.models[index + 1].IsWork, "estate: it is the last of the cars, so the numbers of the others did not move");
            VehicleModelConfig e = config.Model(index);
            Check(e.Tier == VehicleTier.Top && e.seats == 5 && e.Energy == EnergyKind.Hybrid && e.driver_display && e.driver_map, "estate: top tier, five seats, hybrid, digital instruments with the map");
            Check(VehicleEquipment.AppOf(config, e) == "car_corvane", "estate: it works with the Corvane app");
            bool screen = true, boot = true, thrift = true, price = true, priced = true;
            int smallestOther = int.MaxValue, biggestCheap = 0;
            Vector2 own = CarScreen.SizeOf(e.Screen);
            Vector2 ownPanel = new CabinLayout(e).screen.size;
            for (int i = 0; i < config.models.Length; i++)
            {
                VehicleModelConfig m = config.models[i];
                if (m.IsWork)
                {
                    // Vans and trucks are no cars: they have more room, drink more, and only companies buy them.
                    continue;
                }
                priced &= m.price_cents > 0 && m.boot_litres > 0;
                if (m.Tier == VehicleTier.Cheap)
                {
                    biggestCheap = Mathf.Max(biggestCheap, m.boot_litres);
                }
                else
                {
                    smallestOther = Mathf.Min(smallestOther, m.boot_litres);
                }
                if (i == index)
                {
                    continue;
                }
                Vector2 panel = new CabinLayout(m).screen.size;
                Vector2 units = CarScreen.SizeOf(m.Screen);
                screen &= m.Screen < e.Screen && units.x * units.y < own.x * own.y && panel.x * panel.y < ownPanel.x * ownPanel.y;
                boot &= VehicleBoot.Litres(m) < VehicleBoot.Litres(e);
                thrift &= (!m.UsesFuel || m.fuel_l_per_100km > e.fuel_l_per_100km) && (!m.UsesBattery || m.battery_kwh_per_100km > e.battery_kwh_per_100km);
                price &= m.Tier == VehicleTier.Super ? m.price_cents > e.price_cents : m.price_cents < e.price_cents;
            }
            Check(screen, "estate: the biggest screen of all cars, on the glass and in what it shows");
            Check(boot && biggestCheap < smallestOther, "boots: the estate has the biggest, the small cars the smallest");
            Check(thrift, "estate: uses the least fuel and the least charge of all");
            Check(price && priced, "prices: every model has one; the estate costs more than the other top cars and less than the supercar");
            Check(VehicleBoot.Fits(e, 700, 20) && !VehicleBoot.Fits(e, 700, 21) && !VehicleBoot.Fits(e, 0, -1), "boots: what fits goes by litres");
            CabinLayout cabin = new CabinLayout(e);
            float left = cabin.screen.centre.x - cabin.screen.size.x * 0.5f;
            float right = cabin.screen.centre.x + cabin.screen.size.x * 0.5f;
            Check(left > cabin.instruments.centre.x + cabin.instruments.size.x * 0.5f && right < cabin.sideX - 0.16f, "estate: its screen fits between the instruments and the vent by the door");
            Check(VehicleStyle.For(e, new VehicleLayout(e)).shape == VehicleShape.Estate, "estate: drawn as an estate");
        }

        /// <summary>The live server keeps its own file at an update: new models have to come without anybody editing it.</summary>
        private static void KeptFile(VehicleConfig defaults)
        {
            VehicleConfig kept = VehicleConfig.Parse(VehicleConfigStore.DefaultsJson());
            kept.economy.fuel_cents_per_litre = 251;
            kept.models[2].top_speed_kmh = 171f;
            List<VehicleModelConfig> less = new List<VehicleModelConfig>(kept.models);
            less.RemoveAt(kept.ModelIndex(Estate));
            kept.models = less.ToArray();
            foreach (int version in new[] { 5, VehicleConfig.CurrentVersion })
            {
                kept.version = version;
                string json = JsonUtility.ToJson(kept);
                if (version == 5)
                {
                    json = json.Replace("\"boot_litres\":", "\"x_boot\":").Replace("\"price_cents\":", "\"x_price\":");
                }
                VehicleConfig read = VehicleConfig.Parse(VehicleConfigStore.Upgraded(json));
                int at = read.ModelIndex(Estate);
                bool same = at == read.models.Length - 1 && JsonUtility.ToJson(read.models[at]) == JsonUtility.ToJson(defaults.models[defaults.ModelIndex(Estate)]);
                Check(same, "kept config, version " + version + ": the missing model comes from the example");
                Check(read.economy.fuel_cents_per_litre == 251 && Mathf.Approximately(read.models[2].top_speed_kmh, 171f) && read.models.Length == defaults.models.Length, "kept config, version " + version + ": its own numbers stay");
                Check(read.models[0].boot_litres == defaults.models[0].boot_litres && read.models[0].price_cents == defaults.models[0].price_cents, "kept config, version " + version + ": every model has a boot and a price");
            }
            kept.models = new[] { kept.models[0] };
            kept.brands = new[] { kept.brands[0] };
            kept.version = VehicleConfig.CurrentVersion;
            VehicleConfig one = VehicleConfig.Parse(VehicleConfigStore.Upgraded(JsonUtility.ToJson(kept)));
            Check(one.models.Length == defaults.models.Length && one.brands.Length == defaults.brands.Length && VehicleEquipment.AppOf(one, one.Model(one.ModelIndex(Estate))) != null, "kept config: a missing model brings its brand along");
            string full = VehicleConfigStore.DefaultsJson();
            Check(ReferenceEquals(VehicleConfigStore.Upgraded(full), full), "kept config: a complete file is used as it is");
            OnDisk(kept);
        }

        private static void OnDisk(VehicleConfig kept)
        {
            string before = VehicleConfigStore.Json;
            string folder = System.IO.Path.Combine("Temp", "KeptConfig");
            System.IO.Directory.CreateDirectory(folder);
            string path = System.IO.Path.Combine(folder, VehicleConfigStore.FileName);
            string text = JsonUtility.ToJson(kept);
            System.IO.File.WriteAllText(path, text);
            try
            {
                string problem = VehicleConfigStore.LoadRuntime(folder);
                Check(problem == null && VehicleConfigStore.Current.ModelIndex(Estate) >= 0, "kept config: the server starts with the new model");
                Check(System.IO.File.ReadAllText(path) == text, "kept config: the file on the disk is not changed");
            }
            finally
            {
                VehicleConfigStore.Apply(before, out _);
                System.IO.Directory.Delete(folder, true);
            }
        }
    }
}
