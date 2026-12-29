using System;
using System.Globalization;

namespace CityGame.Vehicles
{
    /// <summary>One thing that a garage can change about a car. The order is stored: only add at the end.</summary>
    public enum TuningPart : byte
    {
        Spoiler = 0,
        Splitter = 1,
        Skirts = 2,
        Engine = 3,
        Exhaust = 4,
        Windows = 5,
        Interior = 6
    }

    /// <summary>
    /// What a garage changed about one car, 0 for everything as it left the factory. Small numbers, stored as text in one database column (so a new part
    /// needs no migration) and sent to everybody packed in one ulong. What it does to the car is the "tuning" block of vehicles.config.json.
    /// </summary>
    [Serializable]
    public struct CarTuning : IEquatable<CarTuning>
    {
        public const int Parts = 7;

        public const byte ExhaustSport = 1;
        public const byte ExhaustLoud = 2;
        public const byte WindowsLight = 1;
        public const byte WindowsDark = 2;
        public const byte InteriorComfort = 1;
        public const byte InteriorRace = 2;

        private ulong packed;

        public bool IsStandard => packed == 0;

        public byte this[TuningPart part]
        {
            get => (byte)(packed >> ((int)part * 8));
            set
            {
                int shift = (int)part * 8;
                packed = packed & ~(0xFFUL << shift) | (ulong)value << shift;
            }
        }

        public ulong Pack()
        {
            return packed;
        }

        public static CarTuning Unpack(ulong value)
        {
            return new CarTuning { packed = value };
        }

        /// <summary>The parts that change how the car drives.</summary>
        public CarTuning Driving
        {
            get
            {
                CarTuning t = this;
                t[TuningPart.Windows] = 0;
                t[TuningPart.Exhaust] = 0;
                t[TuningPart.Interior] = this[TuningPart.Interior] == InteriorRace ? InteriorRace : (byte)0;
                return t;
            }
        }

        /// <summary>The parts that change the shape of the car.</summary>
        public CarTuning Shape
        {
            get
            {
                CarTuning t = this;
                t[TuningPart.Windows] = 0;
                t[TuningPart.Engine] = 0;
                t[TuningPart.Interior] = 0;
                return t;
            }
        }

        /// <summary>"2,1,0,3,1,0,0", or nothing for a car as it left the factory.</summary>
        public string ToText()
        {
            if (packed == 0)
            {
                return string.Empty;
            }
            string[] values = new string[Parts];
            for (int i = 0; i < Parts; i++)
            {
                values[i] = this[(TuningPart)i].ToString(CultureInfo.InvariantCulture);
            }
            return string.Join(",", values);
        }

        /// <summary>Reads <see cref="ToText"/>; what is missing or broken is standard.</summary>
        public static CarTuning FromText(string text)
        {
            CarTuning t = default;
            string[] values = string.IsNullOrEmpty(text) ? Array.Empty<string>() : text.Split(',');
            for (int i = 0; i < values.Length && i < Parts; i++)
            {
                if (byte.TryParse(values[i], NumberStyles.None, CultureInfo.InvariantCulture, out byte value))
                {
                    t[(TuningPart)i] = value;
                }
            }
            return t;
        }

        public bool Equals(CarTuning other)
        {
            return packed == other.packed;
        }

        public override bool Equals(object obj)
        {
            return obj is CarTuning other && Equals(other);
        }

        public override int GetHashCode()
        {
            return packed.GetHashCode();
        }
    }

    /// <summary>What tuning does. Part of vehicles.config.json, so every client reckons with the same numbers as the server. Entry 0 is the first step up.</summary>
    [Serializable]
    public class TuningConfig
    {
        /// <summary>Downforce and drag area in m² that a small lip, a spoiler and a big wing add. A car that has a spoiler from the factory gets the difference.</summary>
        public float[] spoiler_downforce = { 0.9f, 2f, 3.4f };
        public float[] spoiler_drag = { 0.01f, 0.04f, 0.09f };
        public float splitter_downforce = 0.7f;
        public float splitter_drag = 0.02f;
        public float skirts_downforce = 0.4f;
        public float skirts_drag = -0.01f;

        /// <summary>Percent more power for the three steps of engine tuning, and more top speed.</summary>
        public float[] engine_power_percent = { 7f, 14f, 22f };
        public float[] engine_top_speed_percent = { 1f, 2.5f, 4f };

        /// <summary>Percent more fuel or energy for the three steps.</summary>
        public float[] engine_use_percent = { 5f, 12f, 20f };

        /// <summary>A race interior: the car weighs this many percent less.</summary>
        public float race_interior_weight_percent = 5f;

        /// <summary>How much louder a sport exhaust and a loud one are.</summary>
        public float sport_exhaust_loudness = 1.25f;
        public float loud_exhaust_loudness = 1.9f;

        public void Limit()
        {
            Limit(ref spoiler_downforce, 0f, 6f);
            Limit(ref spoiler_drag, -0.1f, 0.5f);
            Limit(ref engine_power_percent, 0f, 100f);
            // The top gear has only a few percent left above the top speed of the car.
            Limit(ref engine_top_speed_percent, 0f, 4.5f);
            Limit(ref engine_use_percent, 0f, 200f);
            splitter_downforce = Math.Max(0f, Math.Min(3f, splitter_downforce));
            splitter_drag = Math.Max(-0.1f, Math.Min(0.5f, splitter_drag));
            skirts_downforce = Math.Max(0f, Math.Min(3f, skirts_downforce));
            skirts_drag = Math.Max(-0.1f, Math.Min(0.5f, skirts_drag));
            race_interior_weight_percent = Math.Max(0f, Math.Min(20f, race_interior_weight_percent));
            sport_exhaust_loudness = Math.Max(1f, Math.Min(3f, sport_exhaust_loudness));
            loud_exhaust_loudness = Math.Max(1f, Math.Min(4f, loud_exhaust_loudness));
        }

        private static void Limit(ref float[] steps, float least, float most)
        {
            float[] all = new float[3];
            for (int i = 0; i < all.Length; i++)
            {
                float wanted = steps == null || steps.Length == 0 ? 0f : steps[Math.Min(i, steps.Length - 1)];
                all[i] = Math.Max(least, Math.Min(most, wanted));
            }
            steps = all;
        }

        /// <summary>The number of a step; step 0 (standard) is nothing.</summary>
        public static float Step(float[] steps, int step)
        {
            return step <= 0 || steps.Length == 0 ? 0f : steps[Math.Min(step, steps.Length) - 1];
        }

        public float Loudness(byte exhaust)
        {
            return exhaust == CarTuning.ExhaustLoud ? loud_exhaust_loudness : exhaust == CarTuning.ExhaustSport ? sport_exhaust_loudness : 1f;
        }
    }
}
