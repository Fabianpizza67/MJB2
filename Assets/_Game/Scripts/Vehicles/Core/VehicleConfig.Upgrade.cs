using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    public partial class VehicleConfig
    {
        /// <summary>
        /// Brings a file up to date in memory: what its version did not know yet comes from the defaults, and so does every model it does not
        /// have; everything else (prices, damage, models) stays as it was. So a server whose config file is kept at every update needs no
        /// manual step. False when nothing had to be added. <paramref name="added"/> names the new models.
        /// </summary>
        public bool Upgrade(VehicleConfig defaults, out string added)
        {
            bool old = version < CurrentVersion;
            if (version < 5)
            {
                UpgradeToFive(defaults);
            }
            if (version < 6)
            {
                UpgradeBoots(defaults);
            }
            if (version < 7)
            {
                UpgradeRepairs(defaults);
            }
            if (version < 9)
            {
                UpgradeDownforce(defaults);
            }
            if (version < 10)
            {
                UpgradeLoads(defaults);
            }
            if (version < 11)
            {
                UpgradeTyres(defaults);
            }
            version = Mathf.Max(version, CurrentVersion);
            added = AddMissingModels(defaults);
            return old || added.Length > 0;
        }

        /// <summary>
        /// Version 7: friends drive into each other all the time. Every repair costs half of what the file asks (so prices somebody chose
        /// keep their proportions), and small bumps do nothing; a file that was already gentler keeps its own number.
        /// </summary>
        private void UpgradeRepairs(VehicleConfig defaults)
        {
            VehicleEconomyConfig now = defaults.economy;
            economy.repair_cents_per_point = Half(economy.repair_cents_per_point, now.repair_cents_per_point);
            economy.repair_min_cents = Half(economy.repair_min_cents, now.repair_min_cents);
            economy.repair_kit_cents = Half(economy.repair_kit_cents, now.repair_kit_cents);
            economy.engine_repair_cents = Half(economy.engine_repair_cents, now.engine_repair_cents);
            for (int i = 0; loose_parts != null && loose_parts.rules != null && i < loose_parts.rules.Length; i++)
            {
                LoosePartRule rule = loose_parts.rules[i];
                LoosePartRule same = defaults.loose_parts.Rule(rule.Index);
                rule.repair_cents = Half(rule.repair_cents, same != null ? same.repair_cents : -1);
            }
            damage.min_impact_kmh = Mathf.Max(damage.min_impact_kmh, defaults.damage.min_impact_kmh);
            damage.lights_break_kmh = Mathf.Max(damage.lights_break_kmh, defaults.damage.lights_break_kmh);
        }

        /// <summary>Versions 8 and 9: a spoiler that can be seen presses the car down, and since 9 enough to feel it. A file that already asks for more keeps its number.</summary>
        private void UpgradeDownforce(VehicleConfig defaults)
        {
            for (int i = 0; i < models.Length; i++)
            {
                int index = defaults.ModelIndex(models[i].id);
                if (index >= 0)
                {
                    models[i].downforce_area = Mathf.Max(models[i].downforce_area, defaults.models[index].downforce_area);
                }
            }
        }

        /// <summary>Version 10: what every model may carry. The trucks and trailers themselves are new models and come with <see cref="AddMissingModels"/>.</summary>
        private void UpgradeLoads(VehicleConfig defaults)
        {
            for (int i = 0; i < models.Length; i++)
            {
                int index = defaults.ModelIndex(models[i].id);
                if (index >= 0 && models[i].load_kg <= 0f)
                {
                    models[i].load_kg = defaults.models[index].load_kg;
                }
            }
        }

        /// <summary>
        /// Version 11: engines with a torque curve, wheels that spin and lock, driving aids per car and tyres that wear. The handling levels
        /// belong to that calculation, so they come new as a whole; prices and everything else stay.
        /// </summary>
        private void UpgradeTyres(VehicleConfig defaults)
        {
            handling_levels = defaults.handling_levels;
            tyres = defaults.tyres;
            for (int i = 0; i < models.Length; i++)
            {
                int index = defaults.ModelIndex(models[i].id);
                if (index < 0)
                {
                    continue;
                }
                VehicleModelConfig now = defaults.models[index];
                models[i].abs = now.abs;
                models[i].traction_control = now.traction_control;
                models[i].aids_switch = now.aids_switch;
                models[i].engine = now.engine;
                models[i].front_weight = now.front_weight;
                models[i].tyres_cents = now.tyres_cents;
            }
        }

        /// <summary>Half a price, except when it already is the new one (the file did not have it, so it came from the defaults).</summary>
        private static int Half(int cents, int newDefault)
        {
            return cents == newDefault ? cents : cents / 2;
        }

        /// <summary>Version 6: the boots, and a price for every model that had none.</summary>
        private void UpgradeBoots(VehicleConfig defaults)
        {
            for (int i = 0; i < models.Length; i++)
            {
                int index = defaults.ModelIndex(models[i].id);
                if (index >= 0)
                {
                    models[i].boot_litres = defaults.models[index].boot_litres;
                    models[i].price_cents = models[i].price_cents > 0 ? models[i].price_cents : defaults.models[index].price_cents;
                }
            }
        }

        /// <summary>New models go at the end, so the numbers of the models in the file do not change. A brand comes along when it is new too.</summary>
        private string AddMissingModels(VehicleConfig defaults)
        {
            string added = string.Empty;
            for (int i = 0; i < defaults.models.Length; i++)
            {
                VehicleModelConfig model = defaults.models[i];
                if (ModelIndex(model.id) >= 0)
                {
                    continue;
                }
                Array.Resize(ref models, models.Length + 1);
                models[models.Length - 1] = model;
                added += (added.Length > 0 ? ", " : string.Empty) + model.id;
                AddBrand(defaults, model.brand);
            }
            return added;
        }

        private void AddBrand(VehicleConfig defaults, string name)
        {
            if (Array.Exists(brands, b => string.Equals(b.name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }
            VehicleBrandConfig brand = Array.Find(defaults.brands, b => string.Equals(b.name, name, StringComparison.OrdinalIgnoreCase));
            if (brand != null && !Array.Exists(brands, b => b.id == brand.id))
            {
                Array.Resize(ref brands, brands.Length + 1);
                brands[brands.Length - 1] = brand;
            }
        }

        private void UpgradeToFive(VehicleConfig defaults)
        {
            UpgradeDriving(defaults);
            if (version == 4)
            {
                return;
            }
            damage.seatbelt_injury_factor = defaults.damage.seatbelt_injury_factor;
            if (version == 3)
            {
                return;
            }
            bool oldHandling = version < 2;
            if (oldHandling)
            {
                handling_levels = defaults.handling_levels;
            }
            brands = defaults.brands;
            loose_parts = defaults.loose_parts;
            for (int i = 0; i < models.Length; i++)
            {
                int index = defaults.ModelIndex(models[i].id);
                if (index < 0)
                {
                    continue;
                }
                VehicleModelConfig same = defaults.models[index];
                if (oldHandling)
                {
                    models[i].downforce_area = same.downforce_area;
                }
                models[i].brand = same.brand;
                models[i].screen = same.screen;
                models[i].driver_display = same.driver_display;
                models[i].driver_map = same.driver_map;
            }
        }

        /// <summary>Version 5: numbers that are new in it. What it replaced (brake_g and brake) has no meaning any more.</summary>
        private void UpgradeDriving(VehicleConfig defaults)
        {
            for (int i = 0; i < handling_levels.Length; i++)
            {
                HandlingLevelConfig from = defaults.handling_levels[i];
                HandlingLevelConfig to = handling_levels[i];
                to.stop_factor = from.stop_factor;
                to.lock_seconds = from.lock_seconds;
                to.lock_grip = from.lock_grip;
                to.abs = from.abs;
                to.tip_margin = from.tip_margin;
                to.flip_side_kmh = from.flip_side_kmh;
            }
            // Small bumps do nothing any more. What happens to people who are hit stays as it was in the file.
            damage.min_impact_kmh = defaults.damage.min_impact_kmh;
            damage.points_per_kmh = defaults.damage.points_per_kmh;
            damage.lights_break_kmh = defaults.damage.lights_break_kmh;
            damage.glass_breaks_kmh = defaults.damage.glass_breaks_kmh;
            for (int i = 0; loose_parts != null && loose_parts.rules != null && i < loose_parts.rules.Length; i++)
            {
                for (int j = 0; j < defaults.loose_parts.rules.Length; j++)
                {
                    if (loose_parts.rules[i].part == defaults.loose_parts.rules[j].part)
                    {
                        loose_parts.rules[i].min_hit_kmh = defaults.loose_parts.rules[j].min_hit_kmh;
                    }
                }
            }
            for (int i = 0; i < models.Length; i++)
            {
                int index = defaults.ModelIndex(models[i].id);
                if (index >= 0)
                {
                    VehicleModelConfig same = defaults.models[index];
                    models[i].stop_from_100_m = same.stop_from_100_m;
                    models[i].gears = same.gears;
                    models[i].gear_ratios = same.gear_ratios;
                    models[i].final_drive = same.final_drive;
                    models[i].redline_rpm = same.redline_rpm;
                    models[i].idle_rpm = same.idle_rpm;
                }
            }
        }
    }
}
