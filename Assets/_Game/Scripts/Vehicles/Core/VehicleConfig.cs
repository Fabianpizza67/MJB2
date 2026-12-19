using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>How a car is powered. Hybrids use the battery at low speed and the tank above it.</summary>
    public enum EnergyKind : byte
    {
        Petrol = 0,
        Electric = 1,
        Hybrid = 2
    }

    /// <summary>Price and equipment class. Mid and top cars get a centre screen and (later) a brand app.</summary>
    public enum VehicleTier : byte
    {
        Cheap = 0,
        Mid = 1,
        Top = 2,
        Super = 3,
        Police = 4
    }

    public enum DriveKind : byte
    {
        Front = 0,
        Rear = 1,
        All = 2
    }

    /// <summary>One car model as it is written in vehicles.config.json. Every number is in SI units except where the name says.</summary>
    [Serializable]
    public class VehicleModelConfig
    {
        public string id = "model";
        public string brand = "Brand";
        public string name = "Model";
        public string tier = "cheap";
        public string energy = "petrol";
        public string drive = "front";
        public float mass_kg = 1200f;
        public float power_kw = 70f;
        public float top_speed_kmh = 170f;
        /// <summary>Tyre grip compared with an ordinary car (1).</summary>
        public float grip = 1f;
        /// <summary>Metres from 100 km/h to standing on dry asphalt with the brake fully pressed. Shorter than real cars, because the map is
        /// small. The level's stop_factor multiplies it; rain makes it longer.</summary>
        public float stop_from_100_m = 28f;
        /// <summary>Drag coefficient times frontal area, m².</summary>
        public float drag_area = 0.68f;
        /// <summary>Downforce coefficient times frontal area, m². Presses the tyres down with the square of the speed.</summary>
        public float downforce_area = 0f;
        public float wheelbase = 2.5f;
        public float track = 1.5f;
        public float length = 3.9f;
        public float width = 1.75f;
        public float height = 1.5f;
        public float cg_height = 0.55f;
        public float wheel_radius = 0.31f;
        public float max_steer_deg = 34f;
        public int gears = 5;
        /// <summary>One ratio per forward gear, first gear first. Left out: worked out from the top speed.</summary>
        public float[] gear_ratios = new float[0];
        public float final_drive = 4f;
        public float redline_rpm = 6500f;
        public float idle_rpm = 800f;
        public float fuel_litres = 40f;
        public float fuel_l_per_100km = 6f;
        public float battery_kwh = 0f;
        public float battery_kwh_per_100km = 0f;
        public int seats = 4;
        public int price_cents = 0;

        /// <summary>none, small (clock, radio and speed), centre (tiles) or big (the same, larger). Empty: what fits the tier.</summary>
        public string screen = string.Empty;
        /// <summary>A digital display behind the steering wheel instead of round dials.</summary>
        public bool driver_display = false;
        /// <summary>That display also shows a small map.</summary>
        public bool driver_map = false;

        public VehicleScreen Screen => VehicleEquipment.ParseScreen(screen, Tier);
        public VehicleTier Tier => ParseTier(tier);
        /// <summary>Asked every frame by every car, so the word from the file is only read again when it changed.</summary>
        public EnergyKind Energy
        {
            get
            {
                if (!ReferenceEquals(energyRead, energy))
                {
                    energyRead = energy;
                    energyKind = ParseEnergy(energy);
                }
                return energyKind;
            }
        }

        [System.NonSerialized] private string energyRead;
        [System.NonSerialized] private EnergyKind energyKind;
        public DriveKind Drive => ParseDrive(drive);
        public bool UsesFuel => Energy != EnergyKind.Electric;
        public bool UsesBattery => Energy != EnergyKind.Petrol;
        public string FullName => brand + " " + name;

        public static VehicleTier ParseTier(string text)
        {
            switch ((text ?? string.Empty).ToLowerInvariant())
            {
                case "mid": return VehicleTier.Mid;
                case "top": return VehicleTier.Top;
                case "super": return VehicleTier.Super;
                case "police": return VehicleTier.Police;
                default: return VehicleTier.Cheap;
            }
        }

        public static EnergyKind ParseEnergy(string text)
        {
            switch ((text ?? string.Empty).ToLowerInvariant())
            {
                case "electric": return EnergyKind.Electric;
                case "hybrid": return EnergyKind.Hybrid;
                default: return EnergyKind.Petrol;
            }
        }

        public static DriveKind ParseDrive(string text)
        {
            switch ((text ?? string.Empty).ToLowerInvariant())
            {
                case "rear": return DriveKind.Rear;
                case "all": return DriveKind.All;
                default: return DriveKind.Front;
            }
        }
    }

    /// <summary>
    /// One of the five handling levels: 1 is arcade and grippy, 5 is heavier and slippier. Every value multiplies the model's own
    /// numbers, so all cars keep their character at every level.
    /// </summary>
    [Serializable]
    public class HandlingLevelConfig
    {
        public int level = 1;
        public string name = "Arcade";
        public float grip = 1.2f;
        /// <summary>Slip angle in degrees at which the front and rear tyres grip best. Smaller is sharper; the front higher than the rear
        /// makes the car run wide instead of spinning (understeer).</summary>
        public float front_slip = 8.5f;
        public float rear_slip = 6.5f;
        /// <summary>Grip of the rear tyres compared with the front ones. Above 1 the car runs wide at the limit before the rear steps out.</summary>
        public float rear_grip = 1.1f;
        /// <summary>Grip that is left when a tyre slides far beyond its best slip angle or locks, as a fraction.</summary>
        public float slide_grip = 0.9f;
        /// <summary>Multiplies the model's stop_from_100_m.</summary>
        public float stop_factor = 1f;
        /// <summary>With ABS: seconds the wheels may lock after a stamp on the pedal before it steps in (0 = never lock).</summary>
        public float lock_seconds = 0f;
        /// <summary>Braking that is left with fully locked wheels, as a fraction.</summary>
        public float lock_grip = 0.93f;
        /// <summary>How far the body may swing before the car tips over, as a multiple of the tyres' best side force. Lower tips sooner.</summary>
        public float tip_margin = 1.7f;
        /// <summary>A hit that throws an ordinary car sideways at this speed turns it over.</summary>
        public float flip_side_kmh = 40f;
        public float weight_transfer = 0.4f;
        /// <summary>0..1: pulls the car back toward the path the wheels point at (stability control).</summary>
        public float stability_assist = 0.8f;
        /// <summary>How much of the surface's wet grip loss is felt (0 = none, 1 = all).</summary>
        public float wet_sensitivity = 0.4f;
        public bool abs = true;
        public bool traction_control = true;
        /// <summary>Rear side grip while the handbrake is pulled, as a fraction.</summary>
        public float handbrake_rear_grip = 0.45f;
        /// <summary>Keys and sticks: how far a full press steers past the best grip at speed, as a fraction of the front slip angle.</summary>
        public float steer_margin = 0f;
        /// <summary>Keys and sticks: seconds from straight to the furthest angle allowed at this speed.</summary>
        public float steer_time = 0.22f;
        /// <summary>0..1: help with steering into a slide, for every input. Starts only beyond a small slide.</summary>
        public float steer_assist = 0.35f;
        /// <summary>Heavier cars feel heavier: inertia multiplier.</summary>
        public float inertia = 1f;
    }

    /// <summary>Tyre grip of one surface type, dry and fully wet.</summary>
    [Serializable]
    public class SurfaceConfig
    {
        public string name = "asphalt";
        public float dry = 1f;
        public float wet = 0.75f;
    }

    /// <summary>When crashes start to hurt and how much.</summary>
    [Serializable]
    public class DamageConfig
    {
        public float min_impact_kmh = 15f;
        public float points_per_kmh = 1.1f;
        public float lights_break_kmh = 30f;
        public float glass_breaks_kmh = 45f;
        public float pedestrian_hurt_kmh = 10f;
        public float pedestrian_hospital_kmh = 35f;
        /// <summary>Engine health (0..100) below which the car smokes.</summary>
        public float smoke_below = 30f;
        /// <summary>Engine health below which power starts to drop.</summary>
        public float power_loss_below = 60f;
        /// <summary>What is left of a crash injury for somebody who wears their seatbelt (1 = the belt does nothing).</summary>
        public float seatbelt_injury_factor = 0.4f;
    }

    /// <summary>Prices of the government stations and the garage, all in cents.</summary>
    [Serializable]
    public class VehicleEconomyConfig
    {
        public int fuel_cents_per_litre = 195;
        public int charge_cents_per_kwh = 45;
        public int repair_cents_per_point = 35;
        public int repair_min_cents = 2500;
        public int repair_kit_cents = 4500;
        /// <summary>Health points a repair kit gives back to every damaged part, up to this many.</summary>
        public int repair_kit_restore = 25;
        public int max_cars_per_account = 2;
        /// <summary>A broken engine, on top of the damage, and a mechanic who comes to a car that cannot drive to the garage.</summary>
        public int engine_repair_cents = 35000;
        public int mechanic_cents = 7500;
    }

    /// <summary>
    /// Everything about vehicles that a designer may want to change without code: vehicles.config.json. Defaults are in
    /// Resources/Vehicles/VehicleDefaults.json (the same as server/vehicles.config.example.json); the server reads its runtime
    /// copy next to the executable, sends it to every client (prediction must use the same numbers) and reloads it with
    /// the console command reloadconfig. km/h everywhere players see a speed.
    /// </summary>
    [Serializable]
    public class VehicleConfig
    {
        /// <summary>2 brought the tyre curve, the steering help and the downforce; 3 the brands, the screens and the loose
        /// parts; 4 the seatbelt; 5 the brakes, the gears, tipping over and the gentler damage.</summary>
        public const int CurrentVersion = 5;

        public int version = 1;
        public VehicleEconomyConfig economy = new VehicleEconomyConfig();
        public DamageConfig damage = new DamageConfig();
        public RolloverConfig rollover = new RolloverConfig();
        public LoosePartsConfig loose_parts = new LoosePartsConfig();
        public VehicleBrandConfig[] brands = new VehicleBrandConfig[0];
        public HandlingLevelConfig[] handling_levels = new HandlingLevelConfig[0];
        public SurfaceConfig[] surfaces = new SurfaceConfig[0];
        public VehicleModelConfig[] models = new VehicleModelConfig[0];

        public const int MinLevel = 1;
        public const int MaxLevel = 5;

        /// <summary>Parses and checks a config. Throws FormatException with a plain message when it cannot be used.</summary>
        public static VehicleConfig Parse(string json)
        {
            VehicleConfig config;
            try
            {
                config = JsonUtility.FromJson<VehicleConfig>(json ?? string.Empty);
            }
            catch (ArgumentException)
            {
                throw new FormatException("vehicles.config.json is not valid JSON.");
            }
            if (config == null)
            {
                throw new FormatException("vehicles.config.json is empty.");
            }
            config.Validate();
            return config;
        }

        /// <summary>
        /// Brings an older file up to date in memory: what its version did not know yet comes from the defaults, everything else (prices,
        /// damage, models) stays as it was. So a server whose config file cannot be written needs no manual step. False when it was already
        /// up to date.
        /// </summary>
        public bool Upgrade(VehicleConfig defaults)
        {
            if (version >= CurrentVersion)
            {
                return false;
            }
            UpgradeDriving(defaults);
            if (version == 4)
            {
                version = CurrentVersion;
                return true;
            }
            damage.seatbelt_injury_factor = defaults.damage.seatbelt_injury_factor;
            if (version == 3)
            {
                version = CurrentVersion;
                return true;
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
            version = CurrentVersion;
            return true;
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

        /// <summary>Clamps every number into a range the physics can always handle and checks that the lists are complete.</summary>
        public void Validate()
        {
            economy = economy ?? new VehicleEconomyConfig();
            damage = damage ?? new DamageConfig();
            loose_parts = loose_parts ?? new LoosePartsConfig();
            loose_parts.Validate();
            rollover = rollover ?? new RolloverConfig();
            rollover.Validate();
            VehicleEquipment.ValidateBrands(ref brands);
            if (handling_levels == null || handling_levels.Length != MaxLevel)
            {
                throw new FormatException("vehicles.config.json needs exactly 5 handling_levels.");
            }
            for (int i = 0; i < handling_levels.Length; i++)
            {
                HandlingLevelConfig h = handling_levels[i];
                if (h == null || h.level != i + 1)
                {
                    throw new FormatException("handling_levels must be listed in order 1 to 5.");
                }
                h.grip = Mathf.Clamp(h.grip, 0.4f, 2f);
                h.rear_slip = Mathf.Clamp(h.rear_slip, 3f, 15f);
                h.front_slip = Mathf.Clamp(h.front_slip, h.rear_slip, 20f);
                h.rear_grip = Mathf.Clamp(h.rear_grip, 0.9f, 1.4f);
                h.slide_grip = Mathf.Clamp(h.slide_grip, 0.5f, 1f);
                h.stop_factor = Mathf.Clamp(h.stop_factor, 0.7f, 3f);
                h.lock_seconds = Mathf.Clamp(h.lock_seconds, 0f, 5f);
                h.tip_margin = Mathf.Clamp(h.tip_margin, 1.05f, 5f);
                h.flip_side_kmh = Mathf.Clamp(h.flip_side_kmh, 10f, 200f);
                h.lock_grip = Mathf.Clamp(h.lock_grip, 0.4f, 1f);
                h.weight_transfer = Mathf.Clamp(h.weight_transfer, 0f, 1.5f);
                h.stability_assist = Mathf.Clamp01(h.stability_assist);
                h.wet_sensitivity = Mathf.Clamp(h.wet_sensitivity, 0f, 1.5f);
                h.handbrake_rear_grip = Mathf.Clamp(h.handbrake_rear_grip, 0.1f, 1f);
                h.steer_margin = Mathf.Clamp(h.steer_margin, -0.5f, 2f);
                h.steer_assist = Mathf.Clamp01(h.steer_assist);
                h.steer_time = Mathf.Clamp(h.steer_time, 0.03f, 1f);
                h.inertia = Mathf.Clamp(h.inertia, 0.5f, 2f);
            }
            if (surfaces == null || surfaces.Length == 0)
            {
                throw new FormatException("vehicles.config.json needs at least one surface.");
            }
            for (int i = 0; i < surfaces.Length; i++)
            {
                surfaces[i].dry = Mathf.Clamp(surfaces[i].dry, 0.1f, 1.5f);
                surfaces[i].wet = Mathf.Clamp(surfaces[i].wet, 0.05f, surfaces[i].dry);
            }
            if (models == null || models.Length == 0 || models.Length > 250)
            {
                throw new FormatException("vehicles.config.json needs between 1 and 250 models.");
            }
            for (int i = 0; i < models.Length; i++)
            {
                ValidateModel(models[i]);
                for (int j = 0; j < i; j++)
                {
                    if (models[j].id == models[i].id)
                    {
                        throw new FormatException("Two models are called " + models[i].id + ".");
                    }
                }
            }
            economy.fuel_cents_per_litre = Mathf.Clamp(economy.fuel_cents_per_litre, 0, 100000);
            economy.charge_cents_per_kwh = Mathf.Clamp(economy.charge_cents_per_kwh, 0, 100000);
            economy.repair_cents_per_point = Mathf.Clamp(economy.repair_cents_per_point, 0, 100000);
            economy.repair_min_cents = Mathf.Clamp(economy.repair_min_cents, 0, 10000000);
            economy.repair_kit_cents = Mathf.Clamp(economy.repair_kit_cents, 0, 10000000);
            economy.repair_kit_restore = Mathf.Clamp(economy.repair_kit_restore, 1, 100);
            economy.max_cars_per_account = Mathf.Clamp(economy.max_cars_per_account, 0, 100);
            economy.engine_repair_cents = Mathf.Clamp(economy.engine_repair_cents, 0, 10000000);
            economy.mechanic_cents = Mathf.Clamp(economy.mechanic_cents, 0, 10000000);
            damage.min_impact_kmh = Mathf.Clamp(damage.min_impact_kmh, 1f, 100f);
            damage.points_per_kmh = Mathf.Clamp(damage.points_per_kmh, 0f, 20f);
            damage.smoke_below = Mathf.Clamp(damage.smoke_below, 0f, 100f);
            damage.power_loss_below = Mathf.Clamp(damage.power_loss_below, 1f, 100f);
            damage.seatbelt_injury_factor = Mathf.Clamp01(damage.seatbelt_injury_factor);
            damage.pedestrian_hurt_kmh = Mathf.Clamp(damage.pedestrian_hurt_kmh, 1f, 200f);
            damage.pedestrian_hospital_kmh = Mathf.Clamp(damage.pedestrian_hospital_kmh, damage.pedestrian_hurt_kmh, 300f);
        }

        private static void ValidateModel(VehicleModelConfig m)
        {
            if (m == null || string.IsNullOrEmpty(m.id) || m.id.Length > 32)
            {
                throw new FormatException("Every model needs an id of at most 32 characters.");
            }
            m.brand = string.IsNullOrEmpty(m.brand) ? "Car" : m.brand;
            m.name = string.IsNullOrEmpty(m.name) ? m.id : m.name;
            m.screen = VehicleEquipment.CheckScreen(m);
            m.mass_kg = Mathf.Clamp(m.mass_kg, 400f, 6000f);
            m.power_kw = Mathf.Clamp(m.power_kw, 10f, 1500f);
            m.top_speed_kmh = Mathf.Clamp(m.top_speed_kmh, 20f, 400f);
            m.grip = Mathf.Clamp(m.grip, 0.5f, 2f);
            m.stop_from_100_m = Mathf.Clamp(m.stop_from_100_m, 18f, 120f);
            m.drag_area = Mathf.Clamp(m.drag_area, 0.2f, 3f);
            m.downforce_area = Mathf.Clamp(m.downforce_area, 0f, 4f);
            m.wheelbase = Mathf.Clamp(m.wheelbase, 1.8f, 4f);
            m.track = Mathf.Clamp(m.track, 1.1f, 2.1f);
            m.length = Mathf.Clamp(m.length, m.wheelbase + 0.4f, 6.5f);
            m.width = Mathf.Clamp(m.width, m.track + 0.1f, 2.5f);
            m.height = Mathf.Clamp(m.height, 0.9f, 2.4f);
            m.cg_height = Mathf.Clamp(m.cg_height, 0.3f, 1.2f);
            m.wheel_radius = Mathf.Clamp(m.wheel_radius, 0.22f, 0.45f);
            m.max_steer_deg = Mathf.Clamp(m.max_steer_deg, 15f, 45f);
            m.gears = m.Energy == EnergyKind.Electric ? 1 : Mathf.Clamp(m.gears, 1, 9);
            m.final_drive = Mathf.Clamp(m.final_drive, 1f, 20f);
            m.redline_rpm = Mathf.Clamp(m.redline_rpm, 2000f, 20000f);
            m.idle_rpm = Mathf.Clamp(m.idle_rpm, 400f, m.redline_rpm * 0.3f);
            VehicleTuning.CheckRatios(m);
            m.fuel_litres = Mathf.Clamp(m.fuel_litres, 0f, 200f);
            m.fuel_l_per_100km = Mathf.Clamp(m.fuel_l_per_100km, 0f, 60f);
            m.battery_kwh = Mathf.Clamp(m.battery_kwh, 0f, 200f);
            m.battery_kwh_per_100km = Mathf.Clamp(m.battery_kwh_per_100km, 0f, 80f);
            m.seats = Mathf.Clamp(m.seats, 1, VehicleSeats.Max);
            m.price_cents = Mathf.Max(0, m.price_cents);
            if (m.UsesFuel && m.fuel_litres <= 0f)
            {
                m.fuel_litres = 40f;
            }
            if (m.UsesBattery && m.battery_kwh <= 0f)
            {
                m.battery_kwh = m.Energy == EnergyKind.Hybrid ? 1.5f : 50f;
            }
        }

        public int ModelIndex(string id)
        {
            for (int i = 0; i < models.Length; i++)
            {
                if (string.Equals(models[i].id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        public VehicleModelConfig Model(int index)
        {
            return models[Mathf.Clamp(index, 0, models.Length - 1)];
        }

        public HandlingLevelConfig Level(int level)
        {
            return handling_levels[Mathf.Clamp(level, MinLevel, MaxLevel) - 1];
        }

        /// <summary>Index of a surface by name; 0 (the first, normally asphalt) when unknown.</summary>
        public int SurfaceIndex(string name)
        {
            for (int i = 0; i < surfaces.Length; i++)
            {
                if (surfaces[i].name == name)
                {
                    return i;
                }
            }
            return 0;
        }
    }
}
