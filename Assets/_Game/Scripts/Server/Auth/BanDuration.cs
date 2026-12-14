using System;
using System.Globalization;

namespace CityGame.Server
{
    /// <summary>Ban lengths as typed by admins: "30m", "12h", "2d" or "perm" (stored as no end date).</summary>
    public static class BanDuration
    {
        private const int MaxDays = 3650;

        /// <summary>False for anything unreadable. until is null for a permanent ban.</summary>
        public static bool TryParse(string text, DateTime nowUtc, out DateTime? until)
        {
            until = null;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            text = text.ToLowerInvariant();
            if (text == "perm")
            {
                return true;
            }
            if (text.Length < 2 || !int.TryParse(text.Substring(0, text.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number <= 0)
            {
                return false;
            }
            double minutes;
            switch (text[text.Length - 1])
            {
                case 'm':
                    minutes = number;
                    break;
                case 'h':
                    minutes = number * 60d;
                    break;
                case 'd':
                    minutes = number * 1440d;
                    break;
                default:
                    return false;
            }
            if (minutes > MaxDays * 1440d)
            {
                return false;
            }
            until = nowUtc.AddMinutes(minutes);
            return true;
        }

        public static string Remaining(DateTime? until, DateTime nowUtc)
        {
            if (!until.HasValue)
            {
                return "permanently";
            }
            TimeSpan left = until.Value - nowUtc;
            if (left.TotalDays >= 1d)
            {
                return "for " + (int)left.TotalDays + " d " + left.Hours + " h";
            }
            return left.TotalHours >= 1d ? "for " + (int)left.TotalHours + " h " + left.Minutes + " min"
                : "for " + Math.Max(1, (int)Math.Ceiling(left.TotalMinutes)) + " min";
        }

        /// <summary>The text a banned player sees.</summary>
        public static string Describe(string reason, DateTime? until, DateTime nowUtc)
        {
            return "You are banned " + Remaining(until, nowUtc) + ". Reason: " + (string.IsNullOrEmpty(reason) ? "none given" : reason);
        }
    }
}
