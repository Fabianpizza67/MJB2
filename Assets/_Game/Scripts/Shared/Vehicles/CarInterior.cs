using System;
using System.Globalization;

namespace CityGame.Vehicles
{
    /// <summary>
    /// What the inside of one car is made of: seat material and colour, trim material, dashboard colour and the ambient light. Eight small
    /// numbers, stored as text in one database column (so new choices need no migration) and sent to everybody packed in one ulong.
    /// What a car may have depends on its level (see <see cref="CarInteriorRules"/>).
    /// </summary>
    [Serializable]
    public struct CarInterior : IEquatable<CarInterior>
    {
        public const byte Fabric = 0;
        public const byte Leather = 1;
        public const byte Vinyl = 2;
        public const byte Suede = 3;
        public const byte Plastic = 0;
        public const byte Wood = 1;
        public const byte Metal = 2;

        public byte seat;
        public byte seatColour;
        public byte trim;
        public byte dashColour;
        public byte ambientColour;
        /// <summary>0..10 = 0..100 %.</summary>
        public byte ambientBrightness;
        public byte ambientOn;

        public ulong Pack()
        {
            return seat | (ulong)seatColour << 8 | (ulong)trim << 16 | (ulong)dashColour << 24 | (ulong)ambientColour << 32 | (ulong)ambientBrightness << 40
                | (ulong)ambientOn << 48;
        }

        public static CarInterior Unpack(ulong value)
        {
            return new CarInterior
            {
                seat = (byte)value, seatColour = (byte)(value >> 8), trim = (byte)(value >> 16), dashColour = (byte)(value >> 24),
                ambientColour = (byte)(value >> 32), ambientBrightness = (byte)(value >> 40), ambientOn = (byte)(value >> 48)
            };
        }

        /// <summary>"1,3,2,0,4,6,1": how it is stored.</summary>
        public string ToText()
        {
            return string.Join(",", new[] { seat, seatColour, trim, dashColour, ambientColour, ambientBrightness, ambientOn }.ConvertAllText());
        }

        /// <summary>Reads <see cref="ToText"/>. Null for an empty or broken text: the car then has its standard interior.</summary>
        public static CarInterior? FromText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }
            string[] items = text.Split(',');
            if (items.Length < 7)
            {
                return null;
            }
            byte[] v = new byte[7];
            for (int i = 0; i < v.Length; i++)
            {
                if (!byte.TryParse(items[i], NumberStyles.None, CultureInfo.InvariantCulture, out v[i]))
                {
                    return null;
                }
            }
            return new CarInterior { seat = v[0], seatColour = v[1], trim = v[2], dashColour = v[3], ambientColour = v[4], ambientBrightness = v[5], ambientOn = v[6] };
        }

        public bool Equals(CarInterior other)
        {
            return Pack() == other.Pack();
        }

        public override bool Equals(object obj)
        {
            return obj is CarInterior other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Pack().GetHashCode();
        }
    }

    internal static class CarInteriorText
    {
        public static string[] ConvertAllText(this byte[] values)
        {
            return Array.ConvertAll(values, v => v.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>How rich a car's inside is; follows from the model's tier.</summary>
    public enum CabinLevel : byte
    {
        Cheap = 0,
        Mid = 1,
        Top = 2
    }

    /// <summary>One thing about the interior that can be chosen.</summary>
    public enum InteriorPart : byte
    {
        Seat = 0,
        SeatColour = 1,
        Trim = 2,
        DashColour = 3,
        AmbientColour = 4,
        AmbientBrightness = 5,
        AmbientOn = 6
    }

    /// <summary>The choices and who may have them. Used by the server to check and by the screens to offer.</summary>
    public static class CarInteriorRules
    {
        public const int Parts = 7;
        public const byte MaxBrightness = 10;

        public static readonly string[] SeatNames = { "Fabric", "Leather", "Vinyl", "Suede-style" };
        public static readonly string[] TrimNames = { "Plastic", "Wood-style", "Metal-style" };
        public static readonly string[] ColourNames = { "Black", "Graphite", "Light grey", "Cream", "Tan", "Brown", "Dark red", "Navy" };
        public static readonly string[] AmbientNames = { "White", "Amber", "Red", "Pink", "Purple", "Blue", "Turquoise", "Green" };
        public static readonly string[] PartNames = { "Seat material", "Seat colour", "Trim", "Dashboard colour", "Ambient colour", "Ambient brightness", "Ambient light" };
        /// <summary>The names in the console command.</summary>
        public static readonly string[] PartIds = { "seat", "seatcolour", "trim", "dash", "ambient", "brightness", "light" };

        /// <summary>How many values a part has for a car of this level; 1 means there is no choice.</summary>
        public static int Choices(CabinLevel level, InteriorPart part)
        {
            switch (part)
            {
                case InteriorPart.Seat: return level == CabinLevel.Cheap ? 1 : SeatNames.Length;
                case InteriorPart.Trim: return level == CabinLevel.Cheap ? 1 : TrimNames.Length;
                // Cheap cars: plain grey shades only.
                case InteriorPart.SeatColour:
                case InteriorPart.DashColour: return level == CabinLevel.Cheap ? 3 : ColourNames.Length;
                case InteriorPart.AmbientColour: return level == CabinLevel.Cheap ? 1 : AmbientNames.Length;
                case InteriorPart.AmbientBrightness: return level == CabinLevel.Cheap ? 1 : MaxBrightness + 1;
                default: return level == CabinLevel.Cheap ? 1 : 2;
            }
        }

        public static CarInterior Standard(CabinLevel level)
        {
            switch (level)
            {
                case CabinLevel.Top:
                    return new CarInterior { seat = CarInterior.Leather, seatColour = 4, trim = CarInterior.Wood, dashColour = 0, ambientColour = 5, ambientBrightness = 6, ambientOn = 1 };
                case CabinLevel.Mid:
                    return new CarInterior { seat = CarInterior.Fabric, seatColour = 7, trim = CarInterior.Metal, dashColour = 1, ambientColour = 0, ambientBrightness = 4, ambientOn = 0 };
                default:
                    return new CarInterior { seatColour = 1, dashColour = 1 };
            }
        }

        public static byte Get(in CarInterior interior, InteriorPart part)
        {
            return (byte)(interior.Pack() >> ((int)part * 8));
        }

        public static CarInterior With(in CarInterior interior, InteriorPart part, byte value)
        {
            int shift = (int)part * 8;
            return CarInterior.Unpack(interior.Pack() & ~(0xFFUL << shift) | (ulong)value << shift);
        }

        public static bool IsAllowed(CabinLevel level, InteriorPart part, int value)
        {
            return (int)part < Parts && value >= 0 && value < Choices(level, part);
        }

        /// <summary>What is stored, made valid for this car: anything it may not have becomes the standard.</summary>
        public static CarInterior Clean(CabinLevel level, CarInterior? stored)
        {
            CarInterior standard = Standard(level);
            CarInterior result = stored ?? standard;
            for (int i = 0; i < Parts; i++)
            {
                InteriorPart part = (InteriorPart)i;
                if (!IsAllowed(level, part, Get(result, part)))
                {
                    result = With(result, part, Get(standard, part));
                }
            }
            return result;
        }

        /// <summary>The words for a value ("Leather", "60 %", "On").</summary>
        public static string ValueName(InteriorPart part, int value)
        {
            switch (part)
            {
                case InteriorPart.Seat: return Name(SeatNames, value);
                case InteriorPart.Trim: return Name(TrimNames, value);
                case InteriorPart.SeatColour:
                case InteriorPart.DashColour: return Name(ColourNames, value);
                case InteriorPart.AmbientColour: return Name(AmbientNames, value);
                case InteriorPart.AmbientBrightness: return (value * 10).ToString(CultureInfo.InvariantCulture) + " %";
                default: return value != 0 ? "On" : "Off";
            }
        }

        private static string Name(string[] names, int value)
        {
            return value >= 0 && value < names.Length ? names[value] : "?";
        }

        /// <summary>Reads a console word: a number or the start of a name ("leath", "light grey" written as lightgrey). -1 when unknown.</summary>
        public static int ParseValue(InteriorPart part, string text)
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
            {
                return part == InteriorPart.AmbientBrightness && number > MaxBrightness ? number / 10 : number;
            }
            string wanted = Plain(text);
            for (int i = 0; wanted.Length > 0 && i < 16; i++)
            {
                string name = Plain(ValueName(part, i));
                if (name.Length > 0 && name.StartsWith(wanted, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }

        public static int ParsePart(string text)
        {
            return Array.IndexOf(PartIds, (text ?? string.Empty).ToLowerInvariant());
        }

        private static string Plain(string text)
        {
            return (text ?? string.Empty).ToLowerInvariant().Replace(" ", string.Empty).Replace("-", string.Empty).Replace("?", string.Empty);
        }
    }
}
