using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Which parts a car can have, what they are called, and which ones the police may write a fine for.</summary>
    public static class CarTuningRules
    {
        /// <summary>The names in the console command.</summary>
        public static readonly string[] PartIds = { "spoiler", "splitter", "skirts", "engine", "exhaust", "windows", "interior" };
        public static readonly string[] PartNames = { "Spoiler", "Front splitter", "Side skirts", "Engine", "Exhaust", "Windows", "Interior" };

        private static readonly string[][] Values =
        {
            new[] { "Standard", "Small lip", "Spoiler", "Big wing" },
            new[] { "Standard", "Front splitter" },
            new[] { "Standard", "Side skirts" },
            new[] { "Standard", "Stage 1", "Stage 2", "Stage 3" },
            new[] { "Standard", "Sport exhaust", "Loud exhaust" },
            new[] { "Clear", "Light tint", "Dark windows" },
            new[] { "Standard", "Comfort interior", "Race interior" }
        };

        /// <summary>Something can be tuned on this car. Vehicles for work and those of the police stay as they are.</summary>
        public static bool CanTune(VehicleModelConfig model)
        {
            return !model.IsWork && !model.HasSiren;
        }

        /// <summary>How many values a part has on this car, the standard one counted. 1 means there is no choice.</summary>
        public static int Choices(VehicleModelConfig model, TuningPart part)
        {
            if (!CanTune(model) || (int)part >= CarTuning.Parts)
            {
                return 1;
            }
            return part == TuningPart.Exhaust && model.Energy == EnergyKind.Electric ? 1 : Values[(int)part].Length;
        }

        /// <summary>The rich materials of a comfort interior are standard on better cars, so only simple cars can have it.</summary>
        public static bool IsAllowed(VehicleModelConfig model, TuningPart part, int value)
        {
            return value >= 0 && value < Choices(model, part)
                && !(part == TuningPart.Interior && value == CarTuning.InteriorComfort && CabinLayout.LevelOf(model.Tier) != CabinLevel.Cheap);
        }

        /// <summary>What is stored, made valid for this car.</summary>
        public static CarTuning Clean(VehicleModelConfig model, CarTuning stored)
        {
            CarTuning result = default;
            for (int i = 0; i < CarTuning.Parts; i++)
            {
                TuningPart part = (TuningPart)i;
                result[part] = IsAllowed(model, part, stored[part]) ? stored[part] : (byte)0;
            }
            return result;
        }

        public static string NameOf(TuningPart part, int value)
        {
            string[] names = Values[(int)part];
            return value >= 0 && value < names.Length ? names[value] : "?";
        }

        public static int ParsePart(string text)
        {
            return Array.IndexOf(PartIds, (text ?? string.Empty).ToLowerInvariant());
        }

        /// <summary>How rich the choices for the inside are: a simple car with another interior has those of a better one.</summary>
        public static CabinLevel InteriorLevel(VehicleModelConfig model, CarTuning tuning)
        {
            CabinLevel level = CabinLayout.LevelOf(model.Tier);
            return level == CabinLevel.Cheap && tuning[TuningPart.Interior] != 0 ? CabinLevel.Mid : level;
        }

        /// <summary>The model has a spoiler from the factory.</summary>
        public static bool HasSpoiler(VehicleModelConfig model)
        {
            return model.id == "velcore_fulmine";
        }

        /// <summary>How much area the spoiler adds to what the car has from the factory.</summary>
        public static float SpoilerArea(VehicleModelConfig model, float[] steps, int step)
        {
            // A car with a spoiler of its own gets another one instead of a second one; it never becomes worse than it was.
            return HasSpoiler(model) ? Mathf.Max(0f, TuningConfig.Step(steps, step) - TuningConfig.Step(steps, 2)) : TuningConfig.Step(steps, step);
        }

        /// <summary>With how many kilograms the air presses the car down at a speed.</summary>
        public static int DownforceKilograms(VehicleTuning tuning, float kmh)
        {
            float v = kmh / 3.6f;
            return Mathf.RoundToInt(tuning.downforceK * v * v / VehicleTuning.Gravity);
        }
    }
}
