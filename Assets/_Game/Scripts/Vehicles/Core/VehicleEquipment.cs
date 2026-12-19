using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Which screen a car has in the middle of its dashboard.</summary>
    public enum VehicleScreen : byte
    {
        None = 0,
        /// <summary>Clock, radio and speed only.</summary>
        Small = 1,
        /// <summary>Tiles: navigation, radio, phone and settings.</summary>
        Centre = 2,
        /// <summary>The same as Centre, larger.</summary>
        Big = 3,
        /// <summary>The same as Big and much wider: the largest there is.</summary>
        Wide = 4
    }

    /// <summary>One invented car brand. Its phone app has the id "car_" + id in the phone's app registry.</summary>
    [Serializable]
    public class VehicleBrandConfig
    {
        public string id = string.Empty;
        public string name = string.Empty;
        /// <summary>Six hex digits.</summary>
        public string colour = "445566";
    }

    /// <summary>When one part falls off and what a new one costs.</summary>
    [Serializable]
    public class LoosePartRule
    {
        public string part = string.Empty;
        /// <summary>The health of the part's zone after the hit has to be under this ...</summary>
        public float health_below = 40f;
        /// <summary>... and the hit itself at least this hard.</summary>
        public float min_hit_kmh = 30f;
        public int repair_cents = 15000;

        public int Index => VehicleLooseParts.Find(part);
    }

    /// <summary>Everything about parts that come off.</summary>
    [Serializable]
    public class LoosePartsConfig
    {
        public bool enabled = true;
        /// <summary>How long a part stays on the road.</summary>
        public float keep_seconds = 120f;
        /// <summary>At most this many lying around at once on one computer; the oldest goes first.</summary>
        public int most_on_the_road = 24;
        public LoosePartRule[] rules = new LoosePartRule[0];

        public LoosePartRule Rule(int part)
        {
            for (int i = 0; i < rules.Length; i++)
            {
                if (rules[i].Index == part)
                {
                    return rules[i];
                }
            }
            return null;
        }

        public void Validate()
        {
            rules = rules ?? new LoosePartRule[0];
            keep_seconds = Mathf.Clamp(keep_seconds, 5f, 900f);
            most_on_the_road = Mathf.Clamp(most_on_the_road, 0, 100);
            for (int i = 0; i < rules.Length; i++)
            {
                if (rules[i] == null || rules[i].Index < 0)
                {
                    throw new FormatException("loose_parts has a rule for an unknown part. Parts: " + string.Join(", ", VehicleLooseParts.Ids) + ".");
                }
                rules[i].health_below = Mathf.Clamp(rules[i].health_below, 0f, 100f);
                rules[i].min_hit_kmh = Mathf.Clamp(rules[i].min_hit_kmh, 1f, 400f);
                rules[i].repair_cents = Mathf.Clamp(rules[i].repair_cents, 0, 10000000);
            }
        }
    }

    /// <summary>What comes with a car: the screen that fits its tier and its brand's phone app.</summary>
    public static class VehicleEquipment
    {
        public const string AppPrefix = "car_";

        public static VehicleScreen ParseScreen(string text, VehicleTier tier)
        {
            switch ((text ?? string.Empty).ToLowerInvariant())
            {
                case "none": return VehicleScreen.None;
                case "small": return VehicleScreen.Small;
                case "centre": return VehicleScreen.Centre;
                case "big": return VehicleScreen.Big;
                case "wide": return VehicleScreen.Wide;
                default:
                    return tier == VehicleTier.Cheap ? VehicleScreen.None
                        : tier == VehicleTier.Top || tier == VehicleTier.Super ? VehicleScreen.Big : VehicleScreen.Centre;
            }
        }

        /// <summary>The screen setting of a model, checked. A cheap car never gets the tiles: at most the small screen.</summary>
        public static string CheckScreen(VehicleModelConfig model)
        {
            string text = (model.screen ?? string.Empty).ToLowerInvariant();
            if (text.Length > 0 && text != "none" && text != "small" && text != "centre" && text != "big" && text != "wide")
            {
                throw new FormatException("The screen of " + model.id + " must be none, small, centre, big or wide.");
            }
            if (model.Tier == VehicleTier.Cheap)
            {
                model.driver_display = false;
                if (text == "centre" || text == "big" || text == "wide")
                {
                    text = "small";
                }
            }
            return text;
        }

        public static void ValidateBrands(ref VehicleBrandConfig[] brands)
        {
            brands = brands ?? new VehicleBrandConfig[0];
            for (int i = 0; i < brands.Length; i++)
            {
                if (brands[i] == null || string.IsNullOrEmpty(brands[i].id) || string.IsNullOrEmpty(brands[i].name))
                {
                    throw new FormatException("Every brand needs an id and a name.");
                }
                for (int j = 0; j < i; j++)
                {
                    if (brands[j].id == brands[i].id)
                    {
                        throw new FormatException("Two brands are called " + brands[i].id + ".");
                    }
                }
            }
        }

        /// <summary>Mid and top cars (and the supercar) come with their brand's app; cheap cars and the police car do not.</summary>
        public static bool HasApp(VehicleModelConfig model)
        {
            return model.Tier == VehicleTier.Mid || model.Tier == VehicleTier.Top || model.Tier == VehicleTier.Super;
        }

        /// <summary>The phone app of a model's brand, or null when this car has none.</summary>
        public static string AppOf(VehicleConfig config, VehicleModelConfig model)
        {
            if (!HasApp(model))
            {
                return null;
            }
            for (int i = 0; i < config.brands.Length; i++)
            {
                if (string.Equals(config.brands[i].name, model.brand, StringComparison.OrdinalIgnoreCase))
                {
                    return AppPrefix + config.brands[i].id;
                }
            }
            return null;
        }
    }
}
