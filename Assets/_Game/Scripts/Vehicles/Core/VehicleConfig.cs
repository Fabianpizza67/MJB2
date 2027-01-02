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

        /// <summary>Empty for a car, else "van", "truck", "tractor" (for the farm), "semi" (pulls a trailer), "trailer" or "lifter" (a forklift).</summary>
        public string kind = string.Empty;

        /// <summary>How many crates of goods fit in it. 0 for a car: that takes a few in its boot.</summary>
        public int crates;

        /// <summary>What it may carry, in kilograms. The police weigh it.</summary>
        public float load_kg;

        /// <summary>For a trailer: "box", "fridge", "flat" or "tank". For everything else empty.</summary>
        public string body = string.Empty;
        /// <summary>Litres of room in the boot (shown in the car; storing things comes later, see <see cref="VehicleBoot"/>).</summary>
        public int boot_litres = 300;
        public int price_cents = 0;

        /// <summary>ABS and traction control of the car itself, and a switch for the driver to turn them off. An old or simple car may have none.</summary>
        public bool abs;
        public bool traction_control;
        public bool aids_switch;

        /// <summary>"petrol", "sport" or "diesel". Left out: what fits the kind of vehicle.</summary>
        public string engine = string.Empty;

        /// <summary>The share of the weight on the front wheels. 0: what fits the drive.</summary>
        public float front_weight;

        /// <summary>Four new tyres, in cents. 0: what fits the class.</summary>
        public int tyres_cents;

        public TorqueKind Engine => Energy == EnergyKind.Electric ? TorqueKind.Electric
            : EngineCurve.Parse(engine, Tier == VehicleTier.Super ? TorqueKind.Sport : IsWork ? TorqueKind.Diesel : TorqueKind.Petrol);

        public float FrontWeight => front_weight > 0f ? front_weight : IsTrailer ? 0.53f : Tier == VehicleTier.Super ? 0.45f : Drive == DriveKind.Front ? 0.58f : Drive == DriveKind.Rear ? 0.51f : 0.53f;

        public bool IsWork => !string.IsNullOrEmpty(kind);

        /// <summary>The ambulance of the hospital: a van with a siren and room for somebody who lies down, and never for sale.</summary>
        public const string AmbulanceId = "ambulance";
        public bool IsAmbulance => id == AmbulanceId;
        public bool HasSiren => Tier == VehicleTier.Police || IsAmbulance;

        /// <summary>A seat in the open air: no glass, no doors, no wipers and no belt.</summary>
        public bool OpenSeat => kind == "tractor" || kind == "lifter" || kind == "trailer";

        /// <summary>A truck without a box, made to pull a trailer.</summary>
        public bool IsSemi => kind == "semi";

        /// <summary>Nobody sits in it and it has no engine: a semi pulls it.</summary>
        public bool IsTrailer => kind == "trailer";

        /// <summary>Longer than a parking bay: it stands in the truck yard.</summary>
        public bool IsBig => IsSemi || IsTrailer;

        /// <summary>
        /// The computer may drive it through the town. Not a trailer (nothing pulls it), not a semi (its trailer would cut over the pavement in the narrow
        /// bends of the city) and nothing without a cab: those belong to the harbour, the farms and players.
        /// </summary>
        public bool InTraffic => !HasSiren && !IsBig && !OpenSeat;

        /// <summary>none, small (clock, radio and speed), centre (tiles) or big (the same, larger). Empty: what fits the tier.</summary>
        public string screen = string.Empty;
        /// <summary>A digital display behind the steering wheel instead of round dials.</summary>
        public bool driver_display = false;
        /// <summary>That display also shows a small map.</summary>
        public bool driver_map = false;

        public VehicleScreen Screen => VehicleEquipment.ParseScreen(screen, Tier);
        /// <summary>Like <see cref="Energy"/>: asked every frame, read again only when the word changed.</summary>
        public VehicleTier Tier
        {
            get
            {
                if (!ReferenceEquals(tierRead, tier))
                {
                    tierRead = tier;
                    tierKind = ParseTier(tier);
                }
                return tierKind;
            }
        }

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

        [System.NonSerialized] private string tierRead;
        [System.NonSerialized] private VehicleTier tierKind;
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
        /// <summary>Slip along the wheel at which it grips best, as a share of the speed.</summary>
        public float long_slip = 0.1f;
        /// <summary>Side grip that is always left while the wheels spin or lock, as a fraction. 0 is real.</summary>
        public float side_left = 0.5f;
        /// <summary>The most any engine pulls, as a share of the car's weight: half throttle then asks half of it. High: as strong as it is.</summary>
        public float most_pull = 1.15f;
        public float weight_transfer = 0.4f;
        /// <summary>0..1: pulls the car back toward the path the wheels point at (stability control).</summary>
        public float stability_assist = 0.8f;
        /// <summary>How much of the surface's wet grip loss is felt (0 = none, 1 = all).</summary>
        public float wet_sensitivity = 0.4f;
        /// <summary>True: every car has it at this level. False: only the cars that came with it.</summary>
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

    /// <summary>
    /// Everything about vehicles that a designer may want to change without code: vehicles.config.json. Defaults are in
    /// Resources/Vehicles/VehicleDefaults.json (the same as server/vehicles.config.example.json); the server reads its runtime
    /// copy next to the executable, sends it to every client (prediction must use the same numbers) and reloads it with
    /// the console command reloadconfig. km/h everywhere players see a speed.
    /// </summary>
    [Serializable]
    public partial class VehicleConfig
    {
        /// <summary>2 brought the tyre curve, the steering help and the downforce; 3 the brands, the screens and the loose
        /// parts; 4 the seatbelt; 5 the brakes, the gears, tipping over and the gentler damage; 6 the size of the boot and catalogue prices;
        /// 7 repairs at half the price and bumps that do nothing; 8 more downforce for cars with a spoiler;
        /// 9 tuning, and a spoiler that can be felt from about 100 km/h; 10 trucks that pull trailers, and what a vehicle may carry;
        /// 11 engines with a torque curve, ABS and traction control per car, and tyres that wear.</summary>
        public const int CurrentVersion = 11;

        public int version = 1;
        public VehicleEconomyConfig economy = new VehicleEconomyConfig();
        public DamageConfig damage = new DamageConfig();
        public RolloverConfig rollover = new RolloverConfig();
        public LoosePartsConfig loose_parts = new LoosePartsConfig();
        public CabinConfig cabin = new CabinConfig();
        public TuningConfig tuning = new TuningConfig();
        public TyreConfig tyres = new TyreConfig();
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

        /// <summary>Clamps every number into a range the physics can always handle and checks that the lists are complete.</summary>
        public void Validate()
        {
            economy = economy ?? new VehicleEconomyConfig();
            damage = damage ?? new DamageConfig();
            loose_parts = loose_parts ?? new LoosePartsConfig();
            loose_parts.Validate();
            cabin = cabin ?? new CabinConfig();
            cabin.screens_stay_on_seconds = Mathf.Clamp(cabin.screens_stay_on_seconds, 0f, 600f);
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
                h.long_slip = Mathf.Clamp(h.long_slip, 0.04f, 0.3f);
                h.side_left = Mathf.Clamp(h.side_left, 0f, 1f);
                h.most_pull = Mathf.Clamp(h.most_pull, 0.5f, 10f);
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
            tuning = tuning ?? new TuningConfig();
            tuning.Limit();
            tyres = tyres ?? new TyreConfig();
            tyres.Limit();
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
            m.kind = m.kind == "van" || m.kind == "truck" || m.kind == "tractor" || m.kind == "semi" || m.kind == "trailer" || m.kind == "lifter" ? m.kind : string.Empty;
            m.body = !m.IsTrailer ? string.Empty : m.body == "fridge" || m.body == "flat" || m.body == "tank" ? m.body : "box";
            bool big = m.IsBig;
            m.mass_kg = Mathf.Clamp(m.mass_kg, 400f, big ? 12000f : 6000f);
            m.power_kw = Mathf.Clamp(m.power_kw, 10f, 1500f);
            m.top_speed_kmh = Mathf.Clamp(m.top_speed_kmh, 20f, 400f);
            m.grip = Mathf.Clamp(m.grip, 0.5f, 2f);
            m.stop_from_100_m = Mathf.Clamp(m.stop_from_100_m, 18f, 120f);
            m.drag_area = Mathf.Clamp(m.drag_area, 0.2f, big ? 6f : 3f);
            m.downforce_area = Mathf.Clamp(m.downforce_area, 0f, 8f);
            m.wheelbase = Mathf.Clamp(m.wheelbase, 1.8f, big ? 6f : 4f);
            m.track = Mathf.Clamp(m.track, 1.1f, 2.1f);
            m.length = m.IsTrailer ? Mathf.Clamp(m.length, 7f, 13f) : Mathf.Clamp(m.length, m.wheelbase + 0.4f, 6.5f);
            m.width = Mathf.Clamp(m.width, m.track + 0.1f, 2.5f);
            m.height = Mathf.Clamp(m.height, 0.9f, big ? 3.8f : m.IsWork ? 3.4f : 2.4f);
            m.cg_height = Mathf.Clamp(m.cg_height, 0.3f, big ? 1.8f : 1.2f);
            m.wheel_radius = Mathf.Clamp(m.wheel_radius, 0.22f, m.IsWork ? 0.55f : 0.45f);
            m.crates = m.IsWork ? Mathf.Clamp(m.crates, 0, 60) : 0;
            m.load_kg = Mathf.Clamp(m.load_kg, 0f, 25000f);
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
            m.boot_litres = Mathf.Clamp(m.boot_litres, 0, 5000);
            m.price_cents = Mathf.Max(0, m.price_cents);
            m.tyres_cents = Mathf.Clamp(m.tyres_cents, 0, 100000000);
            m.front_weight = m.front_weight <= 0f ? 0f : Mathf.Clamp(m.front_weight, 0.4f, 0.62f);
            m.aids_switch &= m.abs || m.traction_control;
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
