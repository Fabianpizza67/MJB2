using System;

namespace CityGame.Vehicles
{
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
        public float min_impact_kmh = 25f;
        public float points_per_kmh = 1.1f;
        public float lights_break_kmh = 38f;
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

    /// <summary>Things inside the car. A file that does not have this block yet uses these numbers.</summary>
    [Serializable]
    public class CabinConfig
    {
        /// <summary>How long the screens and the radio stay on after the engine went off or stalled, or after accessory mode ended.</summary>
        public float screens_stay_on_seconds = 8f;
    }

    /// <summary>Prices of the government stations and the garage, all in cents.</summary>
    [Serializable]
    public class VehicleEconomyConfig
    {
        public int fuel_cents_per_litre = 195;
        public int charge_cents_per_kwh = 45;
        public int repair_cents_per_point = 17;
        public int repair_min_cents = 1250;
        public int repair_kit_cents = 2200;
        /// <summary>Health points a repair kit gives back to every damaged part, up to this many.</summary>
        public int repair_kit_restore = 25;
        public int max_cars_per_account = 2;
        /// <summary>A broken engine, on top of the damage, and a mechanic who comes to a car that cannot drive to the garage.</summary>
        public int engine_repair_cents = 17500;
        public int mechanic_cents = 7500;
    }
}
