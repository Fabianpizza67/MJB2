using System;
using System.Globalization;

namespace CityGame.Economy
{
    /// <summary>Money helpers. All amounts are integer euro cents (long), never floats.</summary>
    public static class Money
    {
        /// <summary>Card fee: 1 percent of the total (rounded half up to whole cents), at most 50 cents.</summary>
        public const long CardFeeCapCents = 50;

        private const long MostTypedEuros = 1000000;

        public static long CardFee(long totalCents)
        {
            if (totalCents <= 0)
            {
                return 0;
            }
            long onePercent = (totalCents + 50) / 100;
            return Math.Min(CardFeeCapCents, onePercent);
        }

        /// <summary>Formats cents Dutch style, e.g. 123456 -> "€ 1.234,56".</summary>
        public static string Format(long cents)
        {
            bool negative = cents < 0;
            long absolute = negative ? -cents : cents;
            string euros = (absolute / 100).ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');
            string result = "€ " + euros + "," + (absolute % 100).ToString("00", CultureInfo.InvariantCulture);
            return negative ? "-" + result : result;
        }

        /// <summary>Parses a typed euro amount ("1,29", "1.29", "€ 2", "0,5") into cents. False for anything else.</summary>
        public static bool TryParseEuros(string text, out long cents)
        {
            return TryParseEuros(text, MostTypedEuros, out cents);
        }

        /// <summary>The same with another highest amount.</summary>
        public static bool TryParseEuros(string text, long mostEuros, out long cents)
        {
            cents = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            string cleaned = text.Replace("€", string.Empty).Replace(" ", string.Empty).Replace(',', '.');
            int dot = cleaned.IndexOf('.');
            if (dot >= 0 && (cleaned.IndexOf('.', dot + 1) >= 0 || cleaned.Length - dot - 1 > 2))
            {
                return false;
            }
            if (!decimal.TryParse(cleaned, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal euros))
            {
                return false;
            }
            if (euros < 0m || euros > mostEuros)
            {
                return false;
            }
            cents = (long)decimal.Round(euros * 100m, 0, MidpointRounding.AwayFromZero);
            return true;
        }
    }
}
