using System;
using System.Text;

namespace CityGame.Characters
{
    /// <summary>
    /// The citizen number: 9 random digits, never starting with 0, unique per character and handed out only by the
    /// server. Like a Dutch BSN it identifies a person (names may repeat). On purpose it always FAILS the BSN
    /// "elfproef", so a game number can never be the real number of a real person.
    /// </summary>
    public static class CitizenNumbers
    {
        public const int Length = 9;
        public const int DefaultTries = 100;

        /// <summary>
        /// Draws numbers until one is free. <paramref name="taken"/> says whether a number is already used.
        /// Returns null when no free number was found in <paramref name="tries"/> draws.
        /// </summary>
        public static string Generate(Random random, Func<string, bool> taken, int tries = DefaultTries)
        {
            for (int attempt = 0; attempt < tries; attempt++)
            {
                string number = Draw(random);
                if (!taken(number))
                {
                    return number;
                }
            }
            return null;
        }

        private static string Draw(Random random)
        {
            StringBuilder digits = new StringBuilder(Length);
            while (true)
            {
                digits.Clear();
                digits.Append((char)('1' + random.Next(9)));
                for (int i = 1; i < Length; i++)
                {
                    digits.Append((char)('0' + random.Next(10)));
                }
                string number = digits.ToString();
                if (!PassesElfproef(number))
                {
                    return number;
                }
            }
        }

        /// <summary>True for 9 digits whose weighted sum (9..2, last digit -1) is a multiple of 11, the test real BSNs pass.</summary>
        public static bool PassesElfproef(string number)
        {
            if (!IsWellFormed(number))
            {
                return false;
            }
            int sum = 0;
            for (int i = 0; i < 8; i++)
            {
                sum += (9 - i) * (number[i] - '0');
            }
            sum -= number[8] - '0';
            return sum % 11 == 0;
        }

        /// <summary>Exactly 9 digits and not starting with 0.</summary>
        public static bool IsWellFormed(string number)
        {
            if (number == null || number.Length != Length || number[0] == '0')
            {
                return false;
            }
            for (int i = 0; i < Length; i++)
            {
                if (number[i] < '0' || number[i] > '9')
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Easier to read: "123 456 789".</summary>
        public static string Format(string number)
        {
            return IsWellFormed(number) ? number.Substring(0, 3) + " " + number.Substring(3, 3) + " " + number.Substring(6, 3) : number ?? string.Empty;
        }
    }
}
