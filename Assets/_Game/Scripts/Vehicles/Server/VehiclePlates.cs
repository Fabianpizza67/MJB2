using System;
using System.Collections.Generic;
using System.Text;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Dutch-style number plates in the XX-999-X pattern (two letters, three digits, one letter). Like real Dutch plates only consonants
    /// are used (no vowels, no C, M, Q or W, which look too much like other letters), and letter pairs that read badly are skipped.
    /// Every plate is unique; the server keeps all of them.
    /// </summary>
    public static class VehiclePlates
    {
        public const string Letters = "BDFGHJKLNPRSTVXZ";
        private static readonly string[] BadPairs = { "SS", "SD", "NS", "KK", "PK", "GVD", "TBS" };

        public static bool IsValid(string plate)
        {
            if (plate == null || plate.Length != 8 || plate[2] != '-' || plate[6] != '-')
            {
                return false;
            }
            if (!IsLetter(plate[0]) || !IsLetter(plate[1]) || !IsLetter(plate[7]))
            {
                return false;
            }
            for (int i = 3; i <= 5; i++)
            {
                if (plate[i] < '0' || plate[i] > '9')
                {
                    return false;
                }
            }
            string pair = plate.Substring(0, 2);
            for (int i = 0; i < BadPairs.Length; i++)
            {
                if (BadPairs[i].Length == 2 && pair == BadPairs[i])
                {
                    return false;
                }
            }
            return plate[3] != '0' || plate[4] != '0' || plate[5] != '0';
        }

        /// <summary>Upper case, spaces, dots and dashes removed and the dashes put back; null when it is not a valid plate.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }
            StringBuilder clean = new StringBuilder(8);
            for (int i = 0; i < text.Length; i++)
            {
                char c = char.ToUpperInvariant(text[i]);
                if (c != ' ' && c != '.' && c != '-')
                {
                    clean.Append(c);
                }
            }
            string plate = clean.Length == 6 ? clean.ToString(0, 2) + "-" + clean.ToString(2, 3) + "-" + clean.ToString(5, 1) : clean.ToString();
            return IsValid(plate) ? plate : null;
        }

        /// <summary>A new plate that is not in <paramref name="used"/> (which it is added to).</summary>
        public static string Next(Random random, HashSet<string> used)
        {
            for (int attempt = 0; attempt < 10000; attempt++)
            {
                char[] p = new char[8];
                p[0] = Letters[random.Next(Letters.Length)];
                p[1] = Letters[random.Next(Letters.Length)];
                p[2] = '-';
                p[3] = (char)('0' + random.Next(10));
                p[4] = (char)('0' + random.Next(10));
                p[5] = (char)('0' + random.Next(10));
                p[6] = '-';
                p[7] = Letters[random.Next(Letters.Length)];
                string plate = new string(p);
                if (IsValid(plate) && used.Add(plate))
                {
                    return plate;
                }
            }
            throw new InvalidOperationException("No free number plate found.");
        }

        private static bool IsLetter(char c)
        {
            return Letters.IndexOf(c) >= 0;
        }
    }
}
