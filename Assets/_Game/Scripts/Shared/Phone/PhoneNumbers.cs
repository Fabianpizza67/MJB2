using System;
using System.Globalization;
using System.Text;

namespace CityGame.Phones
{
    /// <summary>Mobile numbers: "06-" and 8 digits.</summary>
    public static class PhoneNumbers
    {
        public const int Length = 11;
        private const string Prefix = "06-";
        private const int MaxTries = 1000;

        /// <summary>A free random number, or null when none was found (in practice never: there are 100 million).</summary>
        public static string Generate(Random random, Func<string, bool> isUsed)
        {
            for (int i = 0; i < MaxTries; i++)
            {
                string number = Prefix + random.Next(0, 100000000).ToString("D8", CultureInfo.InvariantCulture);
                if (!isUsed(number))
                {
                    return number;
                }
            }
            return null;
        }

        /// <summary>Reads what somebody typed ("0612345678", "06 1234 5678", "06-12345678") as a number, or returns null.</summary>
        public static string Parse(string typed)
        {
            if (string.IsNullOrEmpty(typed) || typed.Length > 24)
            {
                return null;
            }
            StringBuilder digits = new StringBuilder(10);
            for (int i = 0; i < typed.Length; i++)
            {
                char c = typed[i];
                if (c >= '0' && c <= '9')
                {
                    digits.Append(c);
                }
                else if (c != ' ' && c != '-')
                {
                    return null;
                }
            }
            return digits.Length == 10 && digits[0] == '0' && digits[1] == '6' ? Prefix + digits.ToString(2, 8) : null;
        }
    }

    /// <summary>What players type into the phone, made safe: no control characters, trimmed and not too long.</summary>
    public static class PhoneText
    {
        public const int MaxName = 30;

        public static string Clean(string text, int maxLength, bool keepLines)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            StringBuilder clean = new StringBuilder(Math.Min(text.Length, maxLength));
            for (int i = 0; i < text.Length && clean.Length < maxLength; i++)
            {
                char c = text[i];
                if (c == '\n' && keepLines)
                {
                    clean.Append(c);
                }
                else if (c == '\n' || c == '\t')
                {
                    clean.Append(' ');
                }
                else if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) && clean.Length + 2 <= maxLength)
                    {
                        clean.Append(c).Append(text[++i]);
                    }
                }
                else if (!char.IsControl(c) && !char.IsLowSurrogate(c))
                {
                    clean.Append(c);
                }
            }
            return clean.ToString().Trim();
        }

        public static bool IsPin(string pin)
        {
            if (pin == null || pin.Length != 4)
            {
                return false;
            }
            for (int i = 0; i < pin.Length; i++)
            {
                if (pin[i] < '0' || pin[i] > '9')
                {
                    return false;
                }
            }
            return true;
        }
    }
}
