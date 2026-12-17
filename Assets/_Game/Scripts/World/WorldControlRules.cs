using System.Globalization;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// The words admins use for the clock and the weather (settime, setweather), shared by the server console, the F10 panel
    /// and the self-tests. The named times fit the December sun of <see cref="DayNightCycle"/> (sunrise 08:00, sunset 17:00).
    /// </summary>
    public static class WorldControlRules
    {
        public const float Morning = 9f;
        public const float Noon = 12.5f;
        public const float Evening = 17.5f;
        public const float Night = 23f;

        public const string TimeWords = "HH:MM or morning|noon|evening|night";
        public const string WeatherWords = "clear|rain|storm";

        /// <summary>"21:30", "7:05", "morning", "noon", "evening" or "night" to hours (0 to 24).</summary>
        public static bool TryParseTime(string text, out float hours)
        {
            hours = 0f;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            string word = text.Trim().ToLowerInvariant();
            switch (word)
            {
                case "morning":
                    hours = Morning;
                    return true;
                case "noon":
                    hours = Noon;
                    return true;
                case "evening":
                    hours = Evening;
                    return true;
                case "night":
                    hours = Night;
                    return true;
            }
            int colon = word.IndexOf(':');
            if (colon < 1 || colon != word.LastIndexOf(':') || word.Length - colon - 1 != 2)
            {
                return false;
            }
            if (!int.TryParse(word.Substring(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out int h)
                || !int.TryParse(word.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int m)
                || h > 23 || m > 59)
            {
                return false;
            }
            hours = h + m / 60f;
            return true;
        }

        public static bool TryParseWeather(string text, out WeatherSetting setting)
        {
            setting = WeatherSetting.Clear;
            switch (string.IsNullOrWhiteSpace(text) ? string.Empty : text.Trim().ToLowerInvariant())
            {
                case "clear":
                    setting = WeatherSetting.Clear;
                    return true;
                case "rain":
                    setting = WeatherSetting.Rain;
                    return true;
                case "storm":
                    setting = WeatherSetting.Storm;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Hours to "HH:MM" (rounded to the minute, 24:00 becomes 00:00).</summary>
        public static string FormatTime(float hours)
        {
            int minutes = Mathf.RoundToInt(Mathf.Repeat(hours, 24f) * 60f) % (24 * 60);
            return (minutes / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (minutes % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        public static string WeatherName(WeatherSetting setting)
        {
            return setting == WeatherSetting.Storm ? "storm" : setting == WeatherSetting.Rain ? "rain" : "clear";
        }
    }
}
