using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>How fast tyres wear, what worn ones still grip and what new ones cost (vehicles.config.json, "tyres").</summary>
    [Serializable]
    public class TyreConfig
    {
        /// <summary>So many kilometres of quiet driving use up a set.</summary>
        public float life_km = 700f;
        /// <summary>Percent of a tyre for every 100 metres it slides instead of rolls: spinning, locked or sideways.</summary>
        public float slide_percent_per_100_m = 1.5f;
        /// <summary>The driver is warned from here, in percent of a new tyre.</summary>
        public float warn_below = 30f;
        /// <summary>Grip of worn out tyres compared with new ones, on a dry and on a wet road.</summary>
        public float worn_grip_dry = 0.8f;
        public float worn_grip_wet = 0.55f;
        /// <summary>Four new tyres for each class of car, and for a van, a truck or a trailer. A model can have its own price (tyres_cents).</summary>
        public int cheap_cents = 28000;
        public int mid_cents = 42000;
        public int top_cents = 76000;
        public int super_cents = 190000;
        public int van_cents = 48000;
        public int truck_cents = 160000;

        public void Limit()
        {
            life_km = Mathf.Clamp(life_km, 1f, 1000000f);
            slide_percent_per_100_m = Mathf.Clamp(slide_percent_per_100_m, 0f, 100f);
            warn_below = Mathf.Clamp(warn_below, 0f, 100f);
            worn_grip_dry = Mathf.Clamp(worn_grip_dry, 0.3f, 1f);
            worn_grip_wet = Mathf.Clamp(worn_grip_wet, 0.2f, worn_grip_dry);
            cheap_cents = Price(cheap_cents);
            mid_cents = Price(mid_cents);
            top_cents = Price(top_cents);
            super_cents = Price(super_cents);
            van_cents = Price(van_cents);
            truck_cents = Price(truck_cents);
        }

        private static int Price(int cents)
        {
            return Mathf.Clamp(cents, 0, 100000000);
        }
    }

    /// <summary>Wear and prices of tyres. Tyres are counted in percent, front and rear apart: 100 is new.</summary>
    public static class TyreRules
    {
        public const float New = 100f;
        /// <summary>A garage offers new tyres for an axle once it is below this.</summary>
        public const float WorthIt = 90f;

        /// <summary>What is left after rolling so many metres and sliding so many.</summary>
        public static float After(TyreConfig config, float percent, float rolled, float slid)
        {
            float worn = rolled * 0.001f / config.life_km * 100f + slid * 0.01f * config.slide_percent_per_100_m;
            return Mathf.Clamp(percent - worn, 0f, New);
        }

        /// <summary>Two new tyres for one axle.</summary>
        public static long AxleCents(TyreConfig config, VehicleModelConfig model)
        {
            int four = model.tyres_cents > 0 ? model.tyres_cents
                : model.IsBig || model.kind == "truck" || model.kind == "tractor" ? config.truck_cents
                : model.IsWork || model.IsAmbulance ? config.van_cents
                : model.Tier == VehicleTier.Super ? config.super_cents
                : model.Tier == VehicleTier.Top || model.Tier == VehicleTier.Police ? config.top_cents
                : model.Tier == VehicleTier.Mid ? config.mid_cents : config.cheap_cents;
            return four / 2;
        }

        /// <summary>A word for a driver.</summary>
        public static string Word(TyreConfig config, float percent)
        {
            return percent >= 75f ? "good" : percent >= config.warn_below ? "used" : percent > 10f ? "worn" : "bald";
        }
    }
}
